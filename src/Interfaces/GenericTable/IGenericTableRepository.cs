using api_finances.src.Models;
using MongoDB.Bson;

namespace api_finances.src.Interfaces
{
    public interface IGenericTableRepository
    {
        Task<List<dynamic>> GetSelectAsync(BsonDocument[] pipeline);
        Task<List<string>> GetExistingCodesAsync(string table, string userId);
        Task<GenericTable?> GetByIdAsync(string id);
        Task<long> NextCodeAsync(string table, string userId);
        Task<GenericTable?> CreateAsync(GenericTable entity);
        Task InsertManyAsync(List<GenericTable> entities);
        Task<GenericTable?> UpdateAsync(GenericTable entity);
        Task<GenericTable> DeleteAsync(GenericTable entity);
    }
}