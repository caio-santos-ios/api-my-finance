using api_finances.src.Models.Base;
using api_finances.src.Models.Nfce;
using api_finances.src.Requests;

namespace api_finances.src.Interfaces
{
    public interface INfceService
    {
        Task<ResponseApi<NfceImportResult?>> ImportFromQrCodeAsync(ImportNfceRequest request);
    }
}
