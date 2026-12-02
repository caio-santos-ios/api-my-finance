using api_finances.src.Helpers;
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
    public class AttachmentService(
        IAttachmentRepository repository,
        UploadHelper uploadHelper
    ) : IAttachmentService
    {
        private static readonly HashSet<string> AllowedExtensions =
        [
            ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp", ".heic", ".heif",
            ".pdf",
            ".xlsx", ".xls", ".csv", ".ods"
        ];

        private const long MaxFileSizeBytes = 15 * 1024 * 1024; // 15 MB

        private static BsonDocument AttachmentProjection => new()
        {
            {"_id", 0},
            {"id", new BsonDocument("$toString", "$_id")},
            {"parentId", 1},
            {"parent", 1},
            {"uri", 1},
            {"fileName", 1},
            {"contentType", 1},
            {"size", 1},
            {"active", 1},
            {"createdAt", 1}
        };

        #region READ
        public async Task<ResponseApi<PaginationApi<List<dynamic>>>> GetAllAsync(GetAllRequest request)
        {
            try
            {
                PaginationUtil<Attachment> pagination = new(request.QueryParams);
                BsonDocument[] pipeline = [
                    new("$match", pagination.PipelineFilter),
                    new("$sort", pagination.PipelineSort),
                    new("$skip", pagination.Skip),
                    new("$limit", pagination.Limit),
                    new("$project", AttachmentProjection),
                    new("$sort", pagination.PipelineSort),
                ];

                List<dynamic> entities = await repository.GetAllAsync(pipeline);
                int count = await repository.GetCountDocumentsAsync(pipeline);
                PaginationApi<List<dynamic>> data = new(entities, count, pagination.PageNumber, pagination.PageSize);
                return new(data, 200, "Anexos listados com sucesso");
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
                PaginationUtil<Attachment> pagination = new(request.QueryParams);
                BsonDocument[] pipeline = [
                    new("$match", pagination.PipelineFilter),
                    new("$sort", pagination.PipelineSort),
                    new("$project", AttachmentProjection),
                    new("$sort", pagination.PipelineSort),
                ];

                List<dynamic> entities = await repository.GetSelectAsync(pipeline);
                return new(entities, 200, "Anexos listados com sucesso");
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
                    new("$project", AttachmentProjection),
                ];

                dynamic? entity = await repository.GetByIdAggregateAsync(pipeline);
                if (entity is null) return new(null, 404, "Anexo não encontrado");
                return new(entity, 200, "Anexo encontrado");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde. {ex.Message}");
            }
        }
        #endregion

        #region CREATE
        public async Task<ResponseApi<Attachment?>> CreateAsync(CreateAttachmentRequest request)
        {
            try
            {
                if (request.File is null || request.File.Length == 0)
                    return new(null, 400, "Selecione um arquivo válido para anexar.");

                if (request.File.Length > MaxFileSizeBytes)
                    return new(null, 400, "O arquivo excede o limite máximo de 15 MB.");

                string extension = Path.GetExtension(request.File.FileName).ToLowerInvariant();
                if (!AllowedExtensions.Contains(extension))
                    return new(null, 400, "Tipo de arquivo não suportado. Envie fotos, PDF ou planilhas (XLSX, XLS, CSV, ODS).");

                Attachment attachment = ObjectMapper.Map<CreateAttachmentRequest, Attachment>(request);

                string uri = await uploadHelper.SaveFileAsync(request.File, request.Parent);
                if (string.IsNullOrWhiteSpace(uri))
                    return new(null, 500, "Falha ao enviar o arquivo para o armazenamento.");

                attachment.Uri = uri;
                attachment.FileName = request.File.FileName;
                attachment.ContentType = request.File.ContentType ?? string.Empty;
                attachment.Size = request.File.Length;

                Attachment? response = await repository.CreateAsync(attachment);
                if (response is null) return new(null, 400, "Falha ao salvar anexo.");

                return new(response, 201, "Anexo criado com sucesso.");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde - {ex.Message}");
            }
        }
        #endregion

        #region UPDATE
        public async Task<ResponseApi<Attachment?>> UpdateAsync(UpdateAttachmentRequest request)
        {
            try
            {
                Attachment? existed = await repository.GetByIdAsync(request.Id);
                if (existed is null) return new(null, 404, "Falha ao atualizar");

                existed.UpdatedAt = DateTime.UtcNow;
                existed.UpdatedBy = request.UpdatedBy;

                Attachment? response = await repository.UpdateAsync(existed);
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
        public async Task<ResponseApi<Attachment>> DeleteAsync(DeleteRequest request)
        {
            try
            {
                Attachment? entity = await repository.GetByIdAsync(request.Id);
                if (entity is null) return new(null, 404, "Anexo não encontrado");

                entity.Deleted = true;
                entity.DeletedAt = DateTime.UtcNow;
                entity.DeletedBy = request.DeletedBy;

                await repository.DeleteAsync(entity);

                return new(entity, 200, "Anexo excluído com sucesso");
            }
            catch (Exception ex)
            {
                return new(null, 500, $"Ocorreu um erro inesperado. Por favor, tente novamente mais tarde. {ex.Message}");
            }
        }
        #endregion
    }
}
