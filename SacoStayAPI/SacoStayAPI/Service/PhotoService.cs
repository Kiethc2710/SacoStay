using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace SacoStayAPI.Service
{
    public class PhotoService : IPhotoService
    {
        private readonly HttpClient _http;
        private readonly IConfiguration _config;

        public PhotoService(HttpClient http, IConfiguration config)
        {
            _http = http;
            _config = config;
        }

        private string BaseUrl => (_config["Supabase:Url"] ?? throw new InvalidOperationException("Missing Supabase URL")).TrimEnd('/');
        private string Bucket => _config["Supabase:Bucket"] ?? "photos";
        private void SetApiKey(HttpRequestMessage request)
        {
            var key = _config["Supabase:ServiceKey"] ?? throw new InvalidOperationException("Missing Supabase service key");
            request.Headers.Add("apikey", key);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }

        public async Task<string> UploadPhotoAsync(IFormFile file, string folderName)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("File ảnh không hợp lệ hoặc trống.");
            var extension = Path.GetExtension(Path.GetFileName(file.FileName)).ToLowerInvariant();
            var path = Uri.EscapeDataString(folderName) + "/" + Guid.NewGuid() + extension;
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/storage/v1/object/{Uri.EscapeDataString(Bucket)}/{path}");
            SetApiKey(request);
            request.Content = new StreamContent(file.OpenReadStream());
            if (MediaTypeHeaderValue.TryParse(file.ContentType, out var contentType))
                request.Content.Headers.ContentType = contentType;
            using var response = await _http.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return $"{BaseUrl}/storage/v1/object/public/{Uri.EscapeDataString(Bucket)}/{path}";
        }

        public async Task<bool> DeletePhotoAsync(string fileUrl)
        {
            if (!Uri.TryCreate(fileUrl, UriKind.Absolute, out var uri)) return false;
            var prefix = $"{BaseUrl}/storage/v1/object/public/{Uri.EscapeDataString(Bucket)}/";
            if (!fileUrl.StartsWith(prefix, StringComparison.Ordinal)) return false;
            var path = fileUrl.Substring(prefix.Length);
            if (string.IsNullOrWhiteSpace(path)) return false;
            using var request = new HttpRequestMessage(HttpMethod.Delete, $"{BaseUrl}/storage/v1/object/{Uri.EscapeDataString(Bucket)}");
            request.Content = JsonContent.Create(new { prefixes = new[] { Uri.UnescapeDataString(path) } });
            SetApiKey(request);
            using var response = await _http.SendAsync(request);
            return response.IsSuccessStatusCode;
        }
    }
}