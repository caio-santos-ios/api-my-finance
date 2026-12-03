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
    public class CategoryService(
        ICategoryRepository repository
    ) : ICategoryService
    {
        private static BsonDocument ParentIdToStringExpr => new("$cond", new BsonDocument
        {
            { "if", new BsonDocument("$in", new BsonArray { "$parentId", new BsonArray { BsonNull.Value, "" } }) },
            { "then", BsonNull.Value },
            { "else", new BsonDocument("$toString", "$parentId") }
        });

        #region READ
        public async Task<ResponseApi<PaginationApi<List<dynamic>>>> GetAllAsync(GetAllRequest request)
        {
            try
            {
                PaginationUtil<Category> pagination = new(request.QueryParams);
                BsonDocument[] pipeline = [
                    new("$match", pagination.PipelineFilter),
                    new("$sort", pagination.PipelineSort),
                    new("$skip", pagination.Skip),
                    new("$limit", pagination.Limit),
                    new("$addFields", new BsonDocument
                    {
                        { "parentObjId", new BsonDocument("$convert", new BsonDocument
                            {
                                { "input", "$parentId" },
                                { "to", "objectId" },
                                { "onError", BsonNull.Value },
                                { "onNull", BsonNull.Value }
                            })
                        }
                    }),
                    MongoUtil.Lookup("categories", ["$parentObjId"], ["$_id"], "_parent", [["deleted", false]], 1),
                    new("$project", new BsonDocument
                    {
                        {"_id", 0},
                        {"id", new BsonDocument("$toString", "$_id")},
                        {"name", 1},
                        {"code", 1},
                        {"type", 1},
                        {"parentId", ParentIdToStringExpr},
                        {"parentName", MongoUtil.First("_parent.name")},
                        {"lifeCostClass", 1},
                        {"lifeCostRecurrence", 1},
                        {"irTreatment", 1},
                        {"irSubtype", 1},
                        {"active", 1},
                        {"createdAt", 1}
                    }),
                    new("$sort", pagination.PipelineSort),
                ];

                List<dynamic> entities = await repository.GetAllAsync(pipeline);
                int count = await repository.GetCountDocumentsAsync(pipeline);
                PaginationApi<List<dynamic>> data = new(entities, count, pagination.PageNumber, pagination.PageSize);
                return new(data, 200, "Categorias listados com sucesso");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde. {ex.Message}");
            }
        }

        public async Task<ResponseApi<List<dynamic>>> GetTreeAsync(
            string userId,
            string? name = null,
            string? type = null,
            DateTime? startDate = null,
            DateTime? endDate = null,
            string? orderBy = null,
            string? sort = null)
        {
            try
            {
                List<Category> all = await repository.GetByUserAsync(userId);
                string? nameFilter = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
                string? typeFilter = string.IsNullOrWhiteSpace(type) ? null : type.Trim().ToLowerInvariant();
                DateTime? endInclusive = endDate.HasValue
                    ? new DateTime(endDate.Value.Year, endDate.Value.Month, endDate.Value.Day, 23, 59, 59, 999, DateTimeKind.Utc)
                    : null;

                bool Matches(Category c)
                {
                    if (nameFilter != null && !c.Name.Contains(nameFilter, StringComparison.OrdinalIgnoreCase)) return false;
                    if (typeFilter != null && !string.Equals(c.Type, typeFilter, StringComparison.OrdinalIgnoreCase)) return false;
                    if (startDate.HasValue && c.CreatedAt < startDate.Value) return false;
                    if (endInclusive.HasValue && c.CreatedAt > endInclusive.Value) return false;
                    return true;
                }

                Dictionary<string, List<Category>> childrenByParent = all
                    .Where(c => !string.IsNullOrEmpty(c.ParentId))
                    .GroupBy(c => c.ParentId!)
                    .ToDictionary(g => g.Key, g => g.OrderBy(x => x.Name).ToList());

                List<Category> parents = all
                    .Where(c => string.IsNullOrEmpty(c.ParentId))
                    .OrderBy(c => c.Name)
                    .ToList();

                bool hasFilter = nameFilter != null || typeFilter != null || startDate.HasValue || endInclusive.HasValue;
                List<dynamic> tree = [];

                foreach (Category parent in parents)
                {
                    List<Category> subs = childrenByParent.TryGetValue(parent.Id, out var list) ? list : [];
                    List<Category> visibleSubs = hasFilter
                        ? (Matches(parent) ? subs : subs.Where(Matches).ToList())
                        : subs;

                    if (hasFilter && !Matches(parent) && visibleSubs.Count == 0)
                        continue;

                    tree.Add(new
                    {
                        id = parent.Id,
                        name = parent.Name,
                        code = parent.Code,
                        type = parent.Type,
                        parentId = (string?)null,
                        parentName = (string?)null,
                        lifeCostClass = parent.LifeCostClass,
                        lifeCostRecurrence = parent.LifeCostRecurrence,
                        irTreatment = parent.IrTreatment,
                        irSubtype = parent.IrSubtype,
                        active = parent.Active,
                        createdAt = parent.CreatedAt,
                        subcategories = visibleSubs.Select(s => new
                        {
                            id = s.Id,
                            name = s.Name,
                            code = s.Code,
                            type = s.Type,
                            parentId = s.ParentId,
                            parentName = parent.Name,
                            lifeCostClass = s.LifeCostClass,
                            lifeCostRecurrence = s.LifeCostRecurrence,
                            irTreatment = s.IrTreatment,
                            irSubtype = s.IrSubtype,
                            active = s.Active,
                            createdAt = s.CreatedAt
                        }).ToList()
                    });
                }

                if (!string.IsNullOrWhiteSpace(orderBy))
                {
                    tree = api_finances.src.Shared.Utils.SortUtil.SortList(tree, orderBy, sort);
                }

                return new(tree, 200, "Árvore de categorias listada com sucesso");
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
                PaginationUtil<Category> pagination = new(request.QueryParams);
                BsonDocument[] pipeline = [
                    new("$match", pagination.PipelineFilter),
                    new("$sort", pagination.PipelineSort),
                    new("$project", new BsonDocument
                    {
                        {"_id", 0},
                        {"id", new BsonDocument("$toString", "$_id")},
                        {"name", 1},
                        {"code", 1},
                        {"type", 1},
                        {"parentId", ParentIdToStringExpr},
                        {"lifeCostClass", 1},
                        {"lifeCostRecurrence", 1},
                        {"irTreatment", 1},
                        {"irSubtype", 1},
                        {"active", 1}
                    }),
                    new("$sort", pagination.PipelineSort),
                ];

                List<dynamic> entities = await repository.GetSelectAsync(pipeline);
                return new(entities, 200, "Categorias listados com sucesso");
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
                        {"parentId", ParentIdToStringExpr}
                    }),
                    new("$project", new BsonDocument
                    {
                        {"_id", 0},
                    }),
                ];

                dynamic? entity = await repository.GetByIdAggregateAsync(pipeline);
                if (entity is null) return new(null, 404, "Categoria não encontrado");
                return new(entity, 200, "Categoria encontrado");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde. {ex.Message}");
            }
        }
        #endregion

        #region CREATE
        public async Task<ResponseApi<Category?>> CreateAsync(CreateCategoryRequest request)
        {
            try
            {
                string? parentId = string.IsNullOrWhiteSpace(request.ParentId) ? null : request.ParentId.Trim();
                string effectiveType = request.Type;

                if (parentId != null)
                {
                    Category? parent = await repository.GetByIdAsync(parentId);
                    if (parent is null)
                        return new(null, 404, "Categoria pai não encontrada.");

                    if (!string.IsNullOrEmpty(parent.ParentId))
                        return new(null, 400, "Não é possível criar uma subcategoria dentro de outra subcategoria.");

                    effectiveType = parent.Type;
                }

                long code = await repository.GetNextCode(request.CreatedBy);
                Category category = new()
                {
                    Name = request.Name,
                    Code = code.ToString()!.PadLeft(6, '0'),
                    CreatedBy = request.CreatedBy,
                    Type = effectiveType,
                    ParentId = parentId,
                    LifeCostClass = string.IsNullOrWhiteSpace(request.LifeCostClass) ? "DISCRETIONARY" : request.LifeCostClass.Trim().ToUpperInvariant(),
                    LifeCostRecurrence = string.IsNullOrWhiteSpace(request.LifeCostRecurrence) ? "VARIABLE" : request.LifeCostRecurrence.Trim().ToUpperInvariant(),
                    IrTreatment = string.IsNullOrWhiteSpace(request.IrTreatment) ? "NONE" : request.IrTreatment.Trim().ToUpperInvariant(),
                    IrSubtype = request.IrSubtype
                };

                Category? response = await repository.CreateAsync(category);
                if (response is null) return new(null, 400, "Falha ao criar conta.");

                return new(response, 201, "Categoria criado com sucesso.");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde - {ex.Message}");
            }
        }
        #endregion

        #region UPDATE
        public async Task<ResponseApi<Category?>> UpdateAsync(UpdateCategoryRequest request)
        {
            try
            {
                Category? existed = await repository.GetByIdAsync(request.Id);
                if (existed is null) return new(null, 404, "Falha ao atualizar");

                string? parentId = string.IsNullOrWhiteSpace(request.ParentId) ? null : request.ParentId.Trim();
                string effectiveType = request.Type;

                if (parentId != null)
                {
                    if (parentId == existed.Id)
                        return new(null, 400, "Uma categoria não pode ser pai de si mesma.");

                    if (await repository.HasActiveSubcategoriesAsync(existed.Id))
                        return new(null, 400, "Esta categoria possui subcategorias e não pode ser convertida em subcategoria.");

                    Category? parent = await repository.GetByIdAsync(parentId);
                    if (parent is null)
                        return new(null, 404, "Categoria pai não encontrada.");

                    if (!string.IsNullOrEmpty(parent.ParentId))
                        return new(null, 400, "Não é possível vincular uma subcategoria a outra subcategoria.");

                    effectiveType = parent.Type;
                }

                existed.UpdatedAt = DateTime.UtcNow;
                existed.UpdatedBy = request.UpdatedBy;
                existed.Name = request.Name;
                existed.Type = effectiveType;
                existed.ParentId = parentId;
                if (!string.IsNullOrWhiteSpace(request.LifeCostClass))
                    existed.LifeCostClass = request.LifeCostClass.Trim().ToUpperInvariant();
                if (!string.IsNullOrWhiteSpace(request.LifeCostRecurrence))
                    existed.LifeCostRecurrence = request.LifeCostRecurrence.Trim().ToUpperInvariant();
                if (!string.IsNullOrWhiteSpace(request.IrTreatment))
                    existed.IrTreatment = request.IrTreatment.Trim().ToUpperInvariant();
                if (request.IrSubtype != null)
                    existed.IrSubtype = request.IrSubtype;

                Category? response = await repository.UpdateAsync(existed);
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
        public async Task<ResponseApi<Category>> DeleteAsync(DeleteRequest request)
        {
            try
            {
                Category? entity = await repository.GetByIdAsync(request.Id);
                if (entity is null) return new(null, 404, "Categoria não encontrado");

                if (string.IsNullOrEmpty(entity.ParentId) && await repository.HasActiveSubcategoriesAsync(entity.Id))
                    return new(null, 400, "Exclua ou mova as subcategorias antes de excluir a categoria principal");

                entity.Deleted = true;
                entity.DeletedAt = DateTime.UtcNow;
                entity.DeletedBy = request.DeletedBy;

                await repository.DeleteAsync(entity);

                return new(entity, 200, "Categoria excluído com sucesso");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde. {ex.Message}");
            }
        }
        #endregion
    }
}
