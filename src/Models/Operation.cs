using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace api_finances.src.Models
{
    public class Operation : ModelBase
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("categoryId")]
        public string CategoryId { get; set; } = string.Empty;

        [BsonElement("subcategoryId")]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? SubcategoryId { get; set; }

        [BsonElement("subcategoryIds")]
        public List<string> SubcategoryIds { get; set; } = [];
        
        [BsonElement("bankId")]
        public string BankId { get; set; } = string.Empty;
        
        [BsonElement("destinationBankId")]
        public string DestinationBankId { get; set; } = string.Empty;
        
        [BsonElement("description")]
        public string Description { get; set; } = string.Empty;

        [BsonElement("value")]
        public decimal Value { get; set; }

        [BsonElement("type")]
        public string Type { get; set; } = string.Empty;

        [BsonElement("origin")]
        public string Origin { get; set; } = string.Empty;

        [BsonElement("originId")]
        public string OriginId { get; set; } = string.Empty;

        [BsonElement("repeat")]
        public bool Repeat { get; set; } = false;

        [BsonElement("planned")]
        public bool Planned { get; set; } = false;

        [BsonElement("thirdParty")]
        public bool ThirdParty { get; set; } = false;

        [BsonElement("recurrence")]
        public string Recurrence { get; set; } = string.Empty;

        [BsonElement("payeeName")]
        public string? PayeeName { get; set; }

        [BsonElement("payeeDocument")]
        public string? PayeeDocument { get; set; }

        [BsonElement("allocations")]
        public List<OperationAllocation> Allocations { get; set; } = [];
    }

    public class OperationAllocation
    {
        [BsonElement("categoryId")]
        public string CategoryId { get; set; } = string.Empty;

        [BsonElement("subcategoryId")]
        public string? SubcategoryId { get; set; }

        [BsonElement("quantity")]
        public decimal Quantity { get; set; } = 1;

        [BsonElement("amount")]
        public decimal Amount { get; set; }

        [BsonElement("description")]
        public string? Description { get; set; }
    }
}