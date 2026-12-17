namespace api_finances.src.Requests
{
    public class ImportNfceRequest
    {
        public string QrCodeOrUrl { get; set; } = string.Empty;
        public string State { get; set; } = "BA";
    }
}
