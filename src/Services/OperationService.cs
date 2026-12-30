using api_finances.src.Interfaces;
using api_finances.src.Models;
using api_finances.src.Models.Base;
using api_finances.src.Requests;
using api_finances.src.Shared.DTOs;
using api_finances.src.Shared.Utils;
using api_finances.src.Utils;
using MongoDB.Bson;

namespace api_finances.src.Services
{
    public class OperationService(
        IOperationRepository repository,
        IAttachmentRepository attachmentRepository
    ) : IOperationService
    {
        private static (List<string> Ids, string? PrimaryId) NormalizeSubcategoryIds(string type, List<string>? subcategoryIds, string? subcategoryId)
        {
            if (type == "transfer") return ([], null);

            List<string> ids = [];
            if (subcategoryIds is { Count: > 0 })
            {
                foreach (string raw in subcategoryIds)
                {
                    if (!string.IsNullOrWhiteSpace(raw))
                    {
                        string trimmed = raw.Trim();
                        if (!ids.Contains(trimmed)) ids.Add(trimmed);
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(subcategoryId))
            {
                string trimmed = subcategoryId.Trim();
                if (!ids.Contains(trimmed)) ids.Add(trimmed);
            }

            return (ids, ids.Count > 0 ? ids[0] : null);
        }

        private static List<OperationAllocation> NormalizeAllocations(string type, List<OperationAllocationRequest>? raw)
        {
            if (type == "transfer" || raw is null || raw.Count == 0) return [];

            List<OperationAllocation> list = [];
            foreach (var item in raw)
            {
                string catId = item.CategoryId?.Trim() ?? string.Empty;
                string? subId = string.IsNullOrWhiteSpace(item.SubcategoryId) ? null : item.SubcategoryId.Trim();
                if (string.IsNullOrEmpty(catId) && string.IsNullOrEmpty(subId)) continue;

                list.Add(new OperationAllocation
                {
                    CategoryId = catId,
                    SubcategoryId = subId,
                    Quantity = item.Quantity > 0 ? item.Quantity : 1,
                    Amount = item.Amount >= 0 ? item.Amount : 0,
                    Description = string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim(),
                });
            }
            return list;
        }

        private static BsonDocument EffectiveSubcategoryIdsExpr => new("$cond", new BsonDocument
        {
            { "if", new BsonDocument("$gt", new BsonArray
                {
                    new BsonDocument("$size", new BsonDocument("$ifNull", new BsonArray { "$subcategoryIds", new BsonArray() })),
                    0
                })
            },
            { "then", "$subcategoryIds" },
            { "else", new BsonDocument("$cond", new BsonDocument
                {
                    { "if", new BsonDocument("$in", new BsonArray { "$subcategoryId", new BsonArray { BsonNull.Value, "" } }) },
                    { "then", new BsonArray() },
                    { "else", new BsonArray { new BsonDocument("$toString", "$subcategoryId") } }
                })
            }
        });

        private static BsonDocument BuildSubcategoriesLookup()
        {
            return new BsonDocument("$lookup", new BsonDocument
            {
                { "from", "categories" },
                { "let", new BsonDocument { { "subObjIds", "$subcategoryObjIds" } } },
                { "pipeline", new BsonArray
                    {
                        new BsonDocument("$match", new BsonDocument
                        {
                            { "$expr", new BsonDocument
                                {
                                    { "$and", new BsonArray
                                        {
                                            new BsonDocument("$in", new BsonArray { "$_id", "$$subObjIds" }),
                                            new BsonDocument("$eq", new BsonArray { "$deleted", false })
                                        }
                                    }
                                }
                            }
                        })
                    }
                },
                { "as", "_subcategories" }
            });
        }

        private static BsonDocument BuildSubcategoryObjIdsField()
        {
            return new BsonDocument("$filter", new BsonDocument
            {
                { "input", new BsonDocument("$map", new BsonDocument
                    {
                        { "input", EffectiveSubcategoryIdsExpr },
                        { "as", "sid" },
                        { "in", new BsonDocument("$convert", new BsonDocument
                            {
                                { "input", "$$sid" },
                                { "to", "objectId" },
                                { "onError", BsonNull.Value },
                                { "onNull", BsonNull.Value }
                            })
                        }
                    })
                },
                { "as", "oid" },
                { "cond", new BsonDocument("$ne", new BsonArray { "$$oid", BsonNull.Value }) }
            });
        }

        private static void NormalizeCategoryFilter(BsonDocument filter)
        {
            if (!filter.Contains("categoryId")) return;
            var val = filter["categoryId"];
            if (val.IsBsonDocument && val.AsBsonDocument.Contains("$eq") && val.AsBsonDocument["$eq"].IsString)
            {
                string raw = val.AsBsonDocument["$eq"].AsString;
                if (ObjectId.TryParse(raw, out ObjectId objId))
                {
                    filter["categoryId"] = new BsonDocument("$in", new BsonArray { raw, objId });
                }
            }
        }

        private static void NormalizeSubcategoryFilter(BsonDocument filter)
        {
            List<string> ids = [];

            if (filter.Contains("subcategoryId"))
            {
                var val = filter["subcategoryId"];
                filter.Remove("subcategoryId");
                if (val.IsBsonDocument && val.AsBsonDocument.Contains("$eq") && val.AsBsonDocument["$eq"].IsString)
                {
                    string raw = val.AsBsonDocument["$eq"].AsString.Trim();
                    if (!string.IsNullOrEmpty(raw) && !ids.Contains(raw)) ids.Add(raw);
                }
            }

            if (filter.Contains("subcategoryIds"))
            {
                var val = filter["subcategoryIds"];
                filter.Remove("subcategoryIds");
                if (val.IsBsonDocument && val.AsBsonDocument.Contains("$eq") && val.AsBsonDocument["$eq"].IsString)
                {
                    foreach (string part in val.AsBsonDocument["$eq"].AsString.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        string trimmed = part.Trim();
                        if (!string.IsNullOrEmpty(trimmed) && !ids.Contains(trimmed)) ids.Add(trimmed);
                    }
                }
            }

            if (ids.Count == 0) return;

            BsonArray stringValues = new(ids.Select(id => (BsonValue)id));
            BsonArray mixedValues = [];
            foreach (string id in ids)
            {
                mixedValues.Add(id);
                if (ObjectId.TryParse(id, out ObjectId objId))
                {
                    mixedValues.Add(objId);
                }
            }

            BsonArray orBranches = [
                new BsonDocument("subcategoryIds", new BsonDocument("$in", stringValues)),
                new BsonDocument("subcategoryId", new BsonDocument("$in", mixedValues)),
            ];

            BsonDocument orDoc = new("$or", orBranches);
            if (filter.Contains("$and") && filter["$and"].IsBsonArray)
            {
                filter["$and"].AsBsonArray.Add(orDoc);
            }
            else if (filter.Contains("$or"))
            {
                var existingOr = filter["$or"];
                filter.Remove("$or");
                filter["$and"] = new BsonArray { new BsonDocument("$or", existingOr), orDoc };
            }
            else
            {
                filter["$or"] = orBranches;
            }
        }

        #region READ
        public async Task<ResponseApi<PaginationApi<List<dynamic>>>> GetAllAsync(GetAllRequest request)
        {
            try
            {
                PaginationUtil<Operation> pagination = new(request.QueryParams);
                NormalizeCategoryFilter(pagination.PipelineFilter);
                NormalizeSubcategoryFilter(pagination.PipelineFilter);
                bool sortAfterProject = pagination.OrderBy is "categoryName" or "bankName";
                List<BsonDocument> pipelineList = [
                    new("$match", pagination.PipelineFilter),
                ];

                if (!sortAfterProject)
                {
                    pipelineList.Add(new("$sort", pagination.PipelineSort));
                    pipelineList.Add(new("$skip", pagination.Skip));
                    pipelineList.Add(new("$limit", pagination.Limit));
                }

                pipelineList.AddRange([

                    new("$addFields", new BsonDocument
                    {
                        { "categoryObjId", new BsonDocument("$cond", new BsonDocument
                            {
                                { "if", new BsonDocument("$in", new BsonArray { "$categoryId", new BsonArray { BsonNull.Value, "" } }) },
                                { "then", BsonNull.Value },
                                { "else", new BsonDocument("$toObjectId", "$categoryId") }
                            })
                        },
                        { "subcategoryObjIds", BuildSubcategoryObjIdsField() },
                        { "bankObjId", new BsonDocument("$cond", new BsonDocument
                            {
                                { "if", new BsonDocument("$in", new BsonArray { "$bankId", new BsonArray { BsonNull.Value, "" } }) },
                                { "then", BsonNull.Value },
                                { "else", new BsonDocument("$toObjectId", "$bankId") }
                            })
                        },
                        { "destinationBankObjId", new BsonDocument("$cond", new BsonDocument
                            {
                                { "if", new BsonDocument("$in", new BsonArray { "$destinationBankId", new BsonArray { BsonNull.Value, "" } }) },
                                { "then", BsonNull.Value },
                                { "else", new BsonDocument("$toObjectId", "$destinationBankId") }
                            })
                        }
                    }),

                    MongoUtil.Lookup("categories", ["$categoryObjId"], ["$_id"], "_categories", [["deleted", false]], 1),
                    BuildSubcategoriesLookup(),
                    MongoUtil.Lookup("banks", ["$bankObjId"], ["$_id"], "_banks", [["deleted", false]], 1),
                    MongoUtil.Lookup("banks", ["$destinationBankObjId"], ["$_id"], "_destinationBanks", [["deleted", false]], 1),

                    new("$project", new BsonDocument
                    {
                        {"_id", 0},
                        {"id", new BsonDocument("$toString", "$_id")},
                        {"description", 1},
                        {"value", 1},
                        {"type", 1},
                        {"active", 1},
                        {"createdAt", 1},
                        {"categoryId", 1},
                        {"subcategoryId", new BsonDocument("$cond", new BsonDocument
                            {
                                { "if", new BsonDocument("$in", new BsonArray { "$subcategoryId", new BsonArray { BsonNull.Value, "" } }) },
                                { "then", BsonNull.Value },
                                { "else", new BsonDocument("$toString", "$subcategoryId") }
                            })
                        },
                        {"subcategoryIds", EffectiveSubcategoryIdsExpr},
                        {"subcategoryName", MongoUtil.First("_subcategories.name")},
                        {"subcategoryNames", "$_subcategories.name"},
                        {"bankId", 1},
                        {"destinationBankId", 1},
                        {"repeat", 1},
                        {"planned", 1},
                        {"thirdParty", 1},
                        {"allocations", 1},
                        {"recurrence", 1},
                        {"payeeName", 1},
                        {"payeeDocument", 1},
                        {"bankName", MongoUtil.First("_banks.name")},
                        {"destinationBankName", MongoUtil.First("_destinationBanks.name")},
                        {"categoryName", new BsonDocument("$cond", new BsonDocument
                            {
                                { "if", new BsonDocument("$in", new BsonArray { "$categoryId", new BsonArray { BsonNull.Value, "" } }) },
                                { "then", "Transferência" },
                                { "else", MongoUtil.First("_categories.name") }
                            })
                        }
                    }),
                    new("$sort", pagination.PipelineSort),
                ]);

                if (sortAfterProject)
                {
                    pipelineList.Add(new("$skip", pagination.Skip));
                    pipelineList.Add(new("$limit", pagination.Limit));
                }

                BsonDocument[] pipeline = [.. pipelineList];

                List<dynamic> entities = await repository.GetAllAsync(pipeline);
                int count = await repository.GetCountDocumentsAsync(pipeline);
                PaginationApi<List<dynamic>> data = new(entities, count, pagination.PageNumber, pagination.PageSize);
                return new(data, 200, "Operações listados com sucesso");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde. {ex.Message}");
            }
        }
        public async Task<ResponseApi<List<dynamic>>> GetSelectAsync(GetAllRequest request)
        {
            try
            {
                PaginationUtil<Operation> pagination = new(request.QueryParams);
                NormalizeCategoryFilter(pagination.PipelineFilter);
                NormalizeSubcategoryFilter(pagination.PipelineFilter);
                BsonDocument[] pipeline = [
                    new("$match", pagination.PipelineFilter),
                    new("$sort", pagination.PipelineSort),

                    new("$addFields", new BsonDocument
                    {
                        { "categoryObjId", new BsonDocument("$cond", new BsonDocument
                            {
                                { "if", new BsonDocument("$in", new BsonArray { "$categoryId", new BsonArray { BsonNull.Value, "" } }) },
                                { "then", BsonNull.Value },
                                { "else", new BsonDocument("$toObjectId", "$categoryId") }
                            })
                        },
                        { "subcategoryObjIds", BuildSubcategoryObjIdsField() },
                        { "bankObjId", new BsonDocument("$cond", new BsonDocument
                            {
                                { "if", new BsonDocument("$in", new BsonArray { "$bankId", new BsonArray { BsonNull.Value, "" } }) },
                                { "then", BsonNull.Value },
                                { "else", new BsonDocument("$toObjectId", "$bankId") }
                            })
                        },
                        { "destinationBankObjId", new BsonDocument("$cond", new BsonDocument
                            {
                                { "if", new BsonDocument("$in", new BsonArray { "$destinationBankId", new BsonArray { BsonNull.Value, "" } }) },
                                { "then", BsonNull.Value },
                                { "else", new BsonDocument("$toObjectId", "$destinationBankId") }
                            })
                        }
                    }),

                    MongoUtil.Lookup("categories", ["$categoryObjId"], ["$_id"], "_categories", [["deleted", false]], 1),
                    BuildSubcategoriesLookup(),
                    MongoUtil.Lookup("banks", ["$bankObjId"], ["$_id"], "_banks", [["deleted", false]], 1),
                    MongoUtil.Lookup("banks", ["$destinationBankObjId"], ["$_id"], "_destinationBanks", [["deleted", false]], 1),

                    new("$project", new BsonDocument
                    {
                        {"_id", 0},
                        {"id", new BsonDocument("$toString", "$_id")},
                        {"description", 1},
                        {"value", 1},
                        {"type", 1},
                        {"active", 1},
                        {"createdAt", 1},
                        {"categoryId", 1},
                        {"subcategoryId", new BsonDocument("$cond", new BsonDocument
                            {
                                { "if", new BsonDocument("$in", new BsonArray { "$subcategoryId", new BsonArray { BsonNull.Value, "" } }) },
                                { "then", BsonNull.Value },
                                { "else", new BsonDocument("$toString", "$subcategoryId") }
                            })
                        },
                        {"subcategoryIds", EffectiveSubcategoryIdsExpr},
                        {"subcategoryName", MongoUtil.First("_subcategories.name")},
                        {"subcategoryNames", "$_subcategories.name"},
                        {"bankId", 1},
                        {"destinationBankId", 1},
                        {"repeat", 1},
                        {"planned", 1},
                        {"thirdParty", 1},
                        {"allocations", 1},
                        {"recurrence", 1},
                        {"payeeName", 1},
                        {"payeeDocument", 1},
                        {"bankName", MongoUtil.First("_banks.name")},
                        {"destinationBankName", MongoUtil.First("_destinationBanks.name")},
                        {"categoryName", new BsonDocument("$cond", new BsonDocument
                            {
                                { "if", new BsonDocument("$in", new BsonArray { "$categoryId", new BsonArray { BsonNull.Value, "" } }) },
                                { "then", "Transferência" },
                                { "else", MongoUtil.First("_categories.name") }
                            })
                        }
                    }),
                    new("$sort", pagination.PipelineSort),
                ];

                List<dynamic> entities = await repository.GetSelectAsync(pipeline);
                return new(entities, 200, "Operações listados com sucesso");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde. {ex.Message}");
            }
        }
        public async Task<ResponseApi<dynamic?>> GetByIdAggregateAsync(string id)
        {
            try
            {
                BsonDocument[] pipeline = [
                    new("$match", new BsonDocument{
                        {"_id", new ObjectId(id)},
                        {"deleted", false}
                    }),
                    new("$addFields", new BsonDocument
                    {
                        {"id", new BsonDocument("$toString", "$_id")},
                        {"subcategoryId", new BsonDocument("$cond", new BsonDocument
                            {
                                { "if", new BsonDocument("$in", new BsonArray { "$subcategoryId", new BsonArray { BsonNull.Value, "" } }) },
                                { "then", BsonNull.Value },
                                { "else", new BsonDocument("$toString", "$subcategoryId") }
                            })
                        },
                        {"subcategoryIds", EffectiveSubcategoryIdsExpr}
                    }),
                    new("$project", new BsonDocument
                    {
                        {"_id", 0},
                    }),
                ];

                dynamic? entity = await repository.GetByIdAggregateAsync(pipeline);
                if (entity is null) return new(null, 404, "Operação não encontrado");
                return new(entity, 200, "Operação encontrado");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde. {ex.Message}");
            }
        }
        #endregion

        #region CREATE
        public async Task<ResponseApi<Operation?>> CreateAsync(CreateOperationRequest request)
        {
            try
            {
                if (request.Type != "transfer" && string.IsNullOrWhiteSpace(request.CategoryId))
                    return new(null, 400, "A Categoria é obrigatória.");

                if (request.Type == "transfer" && string.IsNullOrWhiteSpace(request.DestinationBankId))
                    return new(null, 400, "O Banco de destino é obrigatório.");

                if (request.Repeat && string.IsNullOrWhiteSpace(request.Recurrence))
                    return new(null, 400, "A Recorrência é obrigatória.");

                Operation operation = ObjectMapper.Map<CreateOperationRequest, Operation>(request);
                operation.Planned = request.Type == "expense" && request.Planned;
                operation.ThirdParty = request.Type == "expense" && request.ThirdParty;
                operation.Recurrence = request.Repeat ? request.Recurrence : string.Empty;
                var (subIds, primarySubId) = NormalizeSubcategoryIds(request.Type, request.SubcategoryIds, request.SubcategoryId);
                operation.SubcategoryIds = subIds;
                operation.SubcategoryId = primarySubId;
                operation.Allocations = NormalizeAllocations(request.Type, request.Allocations);

                Operation? response = await repository.CreateAsync(operation);
                if (response is null) return new(null, 400, "Falha ao criar conta.");

                if (!string.IsNullOrEmpty(request.ParentId))
                {
                    List<Attachment> attachments = await attachmentRepository.GetByParentIdAsync(request.ParentId, "operations");
                    foreach (Attachment attachment in attachments)
                    {
                        attachment.ParentId = response.Id;
                        await attachmentRepository.UpdateAsync(attachment);
                    }
                }

                return new(response, 201, "Operação criado com sucesso.");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde - {ex.Message}");
            }
        }
        #endregion

        #region UPDATE
        public async Task<ResponseApi<Operation?>> UpdateAsync(UpdateOperationRequest request)
        {
            try
            {
                if (request.Type != "transfer" && string.IsNullOrWhiteSpace(request.CategoryId))
                    return new(null, 400, "A Categoria é obrigatória.");

                if (request.Type == "transfer" && string.IsNullOrWhiteSpace(request.DestinationBankId))
                    return new(null, 400, "O Banco de destino é obrigatório.");

                if (request.Repeat && string.IsNullOrWhiteSpace(request.Recurrence))
                    return new(null, 400, "A Recorrência é obrigatória.");

                Operation? existed = await repository.GetByIdAsync(request.Id);
                if (existed is null) return new(null, 404, "Falha ao atualizar");

                existed.UpdatedAt = DateTime.UtcNow;
                existed.UpdatedBy = request.UpdatedBy;
                existed.CreatedAt = request.CreatedAt;
                existed.Value = request.Value;
                existed.CategoryId = request.CategoryId;
                var (subIds, primarySubId) = NormalizeSubcategoryIds(request.Type, request.SubcategoryIds, request.SubcategoryId);
                existed.SubcategoryIds = subIds;
                existed.SubcategoryId = primarySubId;
                existed.Allocations = NormalizeAllocations(request.Type, request.Allocations);
                existed.BankId = request.BankId;
                existed.DestinationBankId = request.DestinationBankId;
                existed.Description = request.Description;
                existed.Type = request.Type;
                existed.Repeat = request.Repeat;
                existed.Planned = request.Type == "expense" && request.Planned;
                existed.ThirdParty = request.Type == "expense" && request.ThirdParty;
                existed.Recurrence = request.Repeat ? request.Recurrence : string.Empty;
                existed.PayeeName = request.PayeeName;
                existed.PayeeDocument = request.PayeeDocument;

                Operation? response = await repository.UpdateAsync(existed);
                if (response is null) return new(null, 400, "Falha ao atualizar");

                return new(response, 200, "Atualizado com sucesso");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde. {ex.Message}");
            }
        }
        #endregion

        #region DELETE
        public async Task<ResponseApi<Operation>> DeleteAsync(DeleteRequest request)
        {
            try
            {
                Operation? entity = await repository.GetByIdAsync(request.Id);
                if (entity is null) return new(null, 404, "Operação não encontrado");

                entity.Deleted = true;
                entity.DeletedAt = DateTime.UtcNow;
                entity.DeletedBy = request.DeletedBy;

                await repository.DeleteAsync(entity);

                return new(entity, 204, "Operação excluído com sucesso");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde. {ex.Message}");
            }
        }
        #endregion
    }
}