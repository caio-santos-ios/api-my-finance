using CloudinaryDotNet;
using CloudinaryDotNet.Actions;

namespace api_finances.src.Helpers
{
    public class UploadHelper(Cloudinary cloudinary)
    {
        private readonly string ApiUri = Environment.GetEnvironmentVariable("API_URI") ?? "";

        public async Task<string> SaveFileAsync(IFormFile file, string folder)
        {
            try
            {
                string extension = Path.GetExtension(file.FileName).ToLowerInvariant();
                string fileName = Guid.NewGuid().ToString();

                using var memoryStream = new MemoryStream();
                await file.CopyToAsync(memoryStream);
                memoryStream.Position = 0;

                HashSet<string> imageExtensions = [".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp", ".heic", ".heif"];
                if (imageExtensions.Contains(extension))
                {
                    bool isHeic = extension == ".heic" || extension == ".heif";
                    var imgParams = new ImageUploadParams
                    {
                        File = new FileDescription(fileName + extension, memoryStream),
                        Folder = $"my-finances/{folder}",
                        PublicId = fileName,
                        Format = isHeic ? "jpg" : null
                    };

                    ImageUploadResult imgResult = await cloudinary.UploadAsync(imgParams);
                    return imgResult.SecureUrl?.ToString() ?? "";
                }

                var uploadParams = new RawUploadParams
                {
                    File = new FileDescription(fileName + extension, memoryStream),
                    Folder = $"my-finances/{folder}",
                    PublicId = fileName + extension
                };

                RawUploadResult result = await cloudinary.UploadAsync(uploadParams);

                return result.SecureUrl?.ToString() ?? "";
            }
            catch
            {
                return "";
            }
        }

        public async Task<string> SaveFileV1Async(IFormFile file)
        {
            try
            {
                string uploadDirectory = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads");

                if (!Directory.Exists(uploadDirectory)) Directory.CreateDirectory(uploadDirectory);
                string filePath = Path.Combine(uploadDirectory, file.FileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                return $"{ApiUri}/uploads/{file.FileName}";
            }
            catch
            {
                return "";
            }
        }
    }
}
