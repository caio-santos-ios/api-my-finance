namespace api_finances.src.Models.Nfce
{
    public class NfceItemDto
    {
        public string Code { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Quantity { get; set; } = 1;
        public string Unit { get; set; } = "UN";
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
    }

    public class NfceImportResult
    {
        public string State { get; set; } = "BA";
        public string AccessKey { get; set; } = string.Empty;
        public string IssuerName { get; set; } = string.Empty;
        public DateTime? IssuedAt { get; set; }
        public decimal TotalValue { get; set; }
        public decimal DiscountValue { get; set; }
        public List<NfceItemDto> Items { get; set; } = [];
    }
}
