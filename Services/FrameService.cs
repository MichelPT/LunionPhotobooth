// Services/FrameService.cs
using PhotoboothApp.Views.SelectFrame;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace PhotoboothApp.Services
{
    public class FrameService
    {
        private static FrameService? _instance;
        private static readonly object _lock = new object();
        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private readonly string _framesPath;

        public static FrameService Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        _instance ??= new FrameService();
                    }
                }
                return _instance;
            }
        }

        private FrameService()
        {
            _httpClient = new HttpClient();
            _baseUrl = "http://localhost:5000/api/frames"; // Change to your backend URL

            // Get the application directory
            string appPath = AppDomain.CurrentDomain.BaseDirectory;
            _framesPath = Path.Combine(appPath, "Assets", "Frames");

            // Create directory if it doesn't exist
            if (!Directory.Exists(_framesPath))
            {
                Directory.CreateDirectory(_framesPath);
            }
        }

        public event EventHandler<DownloadProgressEventArgs>? DownloadProgress;

        /// <summary>
        /// Download all frames from backend
        /// </summary>
        public async Task<DownloadResult> DownloadFramesAsync()
        {
            var result = new DownloadResult();

            try
            {
                // Step 1: Fetch frames list from backend
                OnProgressChanged("Mengambil daftar frames...", 0, 0);

                var response = await _httpClient.GetAsync(_baseUrl);

                if (!response.IsSuccessStatusCode)
                {
                    result.Success = false;
                    result.ErrorMessage = $"Gagal mengambil daftar frames: {response.StatusCode}";
                    return result;
                }

                var content = await response.Content.ReadAsStringAsync();
                var apiResponse = JsonSerializer.Deserialize<ApiResponse>(content);

                if (apiResponse?.Data == null || apiResponse.Data.Count == 0)
                {
                    result.Success = true;
                    result.Message = "Tidak ada frames yang tersedia";
                    return result;
                }

                var frames = apiResponse.Data;
                int totalFiles = frames.Count * 2; // Each frame has image + metadata
                int currentFile = 0;

                // Step 2: Download each frame's image and metadata
                foreach (var frame in frames)
                {
                    try
                    {
                        // Download image
                        currentFile++;
                        OnProgressChanged($"Mengunduh gambar: {frame.Name}", currentFile, totalFiles);

                        var imageFileName = Path.GetFileName(frame.ImageUrl);
                        var imagePath = Path.Combine(_framesPath, imageFileName);

                        var imageUrl = $"{_baseUrl}/download/image?fileName={Uri.EscapeDataString(imageFileName)}";
                        await DownloadFileAsync(imageUrl, imagePath);

                        result.DownloadedFiles.Add(imagePath);

                        // Download metadata
                        currentFile++;
                        OnProgressChanged($"Mengunduh metadata: {frame.Name}", currentFile, totalFiles);

                        var metadataFileName = Path.GetFileName(frame.MetadataUrl);
                        var metadataPath = Path.Combine(_framesPath, metadataFileName);

                        var metadataUrl = $"{_baseUrl}/download/metadata?fileName={Uri.EscapeDataString(metadataFileName)}";
                        var metadataResponse = await _httpClient.GetAsync(metadataUrl);

                        if (metadataResponse.IsSuccessStatusCode)
                        {
                            var metadataContent = await metadataResponse.Content.ReadAsStringAsync();
                            var metadataJson = JsonSerializer.Deserialize<MetadataResponse>(metadataContent);

                            if (metadataJson?.Data != null)
                            {
                                await File.WriteAllTextAsync(metadataPath, metadataJson.Data);
                                result.DownloadedFiles.Add(metadataPath);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        result.FailedFiles.Add($"{frame.Name}: {ex.Message}");
                    }
                }

                // Step 3: Clean up old files that are no longer in the backend
                OnProgressChanged("Membersihkan file lama...", totalFiles, totalFiles);
                CleanupOldFiles(frames);

                result.Success = true;
                result.Message = $"Berhasil mengunduh {result.DownloadedFiles.Count} file";

                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"Error: {ex.Message}";
                return result;
            }
        }

        /// <summary>
        /// Download a single file
        /// </summary>
        private async Task DownloadFileAsync(string url, string filePath)
        {
            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var fileBytes = await response.Content.ReadAsByteArrayAsync();
            await File.WriteAllBytesAsync(filePath, fileBytes);
        }

        /// <summary>
        /// Clean up files that no longer exist in backend
        /// </summary>
        private void CleanupOldFiles(List<Frame> currentFrames)
        {
            var currentFiles = new HashSet<string>();

            foreach (var frame in currentFrames)
            {
                currentFiles.Add(Path.GetFileName(frame.ImageUrl).ToLower());
                currentFiles.Add(Path.GetFileName(frame.MetadataUrl).ToLower());
            }

            var localFiles = Directory.GetFiles(_framesPath);

            foreach (var file in localFiles)
            {
                var fileName = Path.GetFileName(file).ToLower();
                if (!currentFiles.Contains(fileName))
                {
                    try
                    {
                        File.Delete(file);
                    }
                    catch
                    {
                        // Ignore deletion errors
                    }
                }
            }
        }

        /// <summary>
        /// Get all local frames
        /// </summary>
        public List<LocalFrame> GetLocalFrames()
        {
            var frames = new List<LocalFrame>();

            if (!Directory.Exists(_framesPath))
                return frames;

            var imageFiles = Directory.GetFiles(_framesPath, "*.png")
                .Concat(Directory.GetFiles(_framesPath, "*.jpg"))
                .Concat(Directory.GetFiles(_framesPath, "*.jpeg"));

            foreach (var imagePath in imageFiles)
            {
                var fileName = Path.GetFileNameWithoutExtension(imagePath);
                var metadataPath = Path.Combine(_framesPath, $"{fileName}.json");

                if (File.Exists(metadataPath))
                {
                    try
                    {
                        var metadata = JsonSerializer.Deserialize<FrameMetadata>(
                            File.ReadAllText(metadataPath));

                        if (metadata != null)
                        {
                            frames.Add(new LocalFrame
                            {
                                Name = metadata.Name ?? fileName,
                                ImagePath = imagePath,
                                MetadataPath = metadataPath,
                                Metadata = metadata
                            });
                        }
                    }
                    catch
                    {
                        // Skip frames with invalid metadata
                    }
                }
            }

            return frames;
        }

        /// <summary>
        /// Check if frames need updating
        /// </summary>
        public async Task<bool> NeedsUpdateAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync(_baseUrl);
                if (!response.IsSuccessStatusCode)
                    return false;

                var content = await response.Content.ReadAsStringAsync();
                var apiResponse = JsonSerializer.Deserialize<ApiResponse>(content);

                if (apiResponse?.Data == null)
                    return false;

                var localFrames = GetLocalFrames();
                return apiResponse.Data.Count != localFrames.Count;
            }
            catch
            {
                return false;
            }
        }

        private void OnProgressChanged(string message, int current, int total)
        {
            DownloadProgress?.Invoke(this, new DownloadProgressEventArgs
            {
                Message = message,
                Current = current,
                Total = total,
                Percentage = total > 0 ? (int)((current * 100.0) / total) : 0
            });
        }
    }
    // Models
    public class DownloadResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public string ErrorMessage { get; set; } = "";
        public List<string> DownloadedFiles { get; set; } = new();
        public List<string> FailedFiles { get; set; } = new();
    }

    public class DownloadProgressEventArgs : EventArgs
    {
        public string Message { get; set; } = "";
        public int Current { get; set; }
        public int Total { get; set; }
        public int Percentage { get; set; }
    }

    public class ApiResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("data")]
        public List<Frame> Data { get; set; } = new();
    }

    public class MetadataResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("data")]
        public string Data { get; set; } = "";
    }

    public class Frame
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("type")]
        public string Type { get; set; } = "";

        [JsonPropertyName("image_url")]
        public string ImageUrl { get; set; } = "";

        [JsonPropertyName("metadata_url")]
        public string MetadataUrl { get; set; } = "";

        [JsonPropertyName("is_active")]
        public bool IsActive { get; set; }

        [JsonPropertyName("created_at")]
        public DateTime CreatedAt { get; set; }

        [JsonPropertyName("updated_at")]
        public DateTime UpdatedAt { get; set; }
    }

    public class LocalFrame
    {
        public string Name { get; set; } = "";
        public string ImagePath { get; set; } = "";
        public string MetadataPath { get; set; } = "";
        public FrameMetadata? Metadata { get; set; }
    }

    public class FrameMetadata
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("type")]
        public string Type { get; set; } = "";

        [JsonPropertyName("width")]
        public int Width { get; set; }

        [JsonPropertyName("height")]
        public int Height { get; set; }

        [JsonPropertyName("positions")]
        public FramePositions? Positions { get; set; }
    }

    public class FramePositions
    {
        [JsonPropertyName("x")]
        public int X { get; set; }

        [JsonPropertyName("y")]
        public int Y { get; set; }

        [JsonPropertyName("width")]
        public int Width { get; set; }

        [JsonPropertyName("height")]
        public int Height { get; set; }
    }
}