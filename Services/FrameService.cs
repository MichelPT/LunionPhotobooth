// Services/FrameService.cs - UPDATED VERSION with active frame filtering
using PhotoboothApp.Views.SelectFrame;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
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
        private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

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
        /// Download frames using efficient sync mechanism
        /// </summary>
        public async Task<DownloadResult> DownloadFramesAsync()
        {
            var result = new DownloadResult();

            try
            {
                // Step 1: Get list of local files
                OnProgressChanged("Memeriksa file lokal...", 0, 0);
                var localFiles = GetLocalFilesList();

                Console.WriteLine($"[FrameService] Found {localFiles.Count} local files");
                foreach (var file in localFiles)
                {
                    Console.WriteLine($"  - {file.Name} ({file.Size} bytes)");
                }

                // Step 2: Call sync endpoint
                OnProgressChanged("Memeriksa pembaruan dari server...", 10, 100);

                var syncRequest = new SyncRequest
                {
                    LocalFiles = localFiles
                };

                // FIXED: Use camelCase JSON serialization
                var jsonContent = JsonSerializer.Serialize(syncRequest, _jsonOptions);
                Console.WriteLine($"[FrameService] Sending sync request JSON:");
                Console.WriteLine(jsonContent);

                var httpContent = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                var syncResponse = await _httpClient.PostAsync($"{_baseUrl}/sync", httpContent);

                if (!syncResponse.IsSuccessStatusCode)
                {
                    var errorContent = await syncResponse.Content.ReadAsStringAsync();
                    Console.WriteLine($"[FrameService] Sync failed with status: {syncResponse.StatusCode}");
                    Console.WriteLine($"[FrameService] Error response: {errorContent}");

                    result.Success = false;
                    result.ErrorMessage = $"Gagal memeriksa sinkronisasi: {syncResponse.StatusCode}\nDetail: {errorContent}";
                    return result;
                }

                var syncContent = await syncResponse.Content.ReadAsStringAsync();
                Console.WriteLine($"[FrameService] Sync response received:");
                Console.WriteLine(syncContent);

                var syncResult = JsonSerializer.Deserialize<SyncApiResponse>(syncContent, _jsonOptions);

                if (syncResult?.Data == null)
                {
                    result.Success = false;
                    result.ErrorMessage = "Gagal membaca response sync";
                    return result;
                }

                Console.WriteLine($"[FrameService] Sync result:");
                Console.WriteLine($"  - Files to download: {syncResult.Data.FilesToDownload.Count}");
                Console.WriteLine($"  - Files to delete: {syncResult.Data.FilesToDelete.Count}");
                Console.WriteLine($"  - Is up to date: {syncResult.Data.IsUpToDate}");

                // Step 3: Check if up-to-date
                if (syncResult.Data.IsUpToDate)
                {
                    OnProgressChanged("Semua frame sudah up-to-date!", 100, 100);
                    result.Success = true;
                    result.Message = "Semua frame sudah up-to-date!";
                    return result;
                }

                // Step 4: Delete files that no longer exist on server OR belong to inactive frames
                foreach (var fileName in syncResult.Data.FilesToDelete)
                {
                    try
                    {
                        var filePath = Path.Combine(_framesPath, fileName);
                        if (File.Exists(filePath))
                        {
                            File.Delete(filePath);
                            Console.WriteLine($"[FrameService] Deleted: {fileName}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[FrameService] Failed to delete {fileName}: {ex.Message}");
                    }
                }

                // Step 5: Download new/updated files
                var filesToDownload = syncResult.Data.FilesToDownload;
                int totalFiles = filesToDownload.Count;
                int currentFile = 0;

                foreach (var fileToSync in filesToDownload)
                {
                    try
                    {
                        currentFile++;
                        var fileName = fileToSync.Name;
                        var filePath = Path.Combine(_framesPath, fileName);

                        OnProgressChanged($"Mengunduh: {fileName}",
                            10 + (currentFile * 80 / totalFiles), 100);

                        Console.WriteLine($"[FrameService] Downloading {currentFile}/{totalFiles}: {fileName}");

                        // Determine if it's metadata or image based on extension
                        if (fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                        {
                            // Download metadata
                            var metadataUrl = $"{_baseUrl}/download/metadata?fileName={Uri.EscapeDataString(fileName)}";
                            var metadataResponse = await _httpClient.GetAsync(metadataUrl);

                            if (metadataResponse.IsSuccessStatusCode)
                            {
                                var metadataContent = await metadataResponse.Content.ReadAsStringAsync();
                                var metadataJson = JsonSerializer.Deserialize<MetadataResponse>(metadataContent, _jsonOptions);

                                if (metadataJson?.Data != null)
                                {
                                    await File.WriteAllTextAsync(filePath, metadataJson.Data);
                                    result.DownloadedFiles.Add(filePath);
                                    Console.WriteLine($"[FrameService] Downloaded metadata: {fileName}");
                                }
                            }
                        }
                        else
                        {
                            // Download image
                            var imageUrl = $"{_baseUrl}/download/image?fileName={Uri.EscapeDataString(fileName)}";
                            await DownloadFileAsync(imageUrl, filePath);
                            result.DownloadedFiles.Add(filePath);
                            Console.WriteLine($"[FrameService] Downloaded image: {fileName}");
                        }
                    }
                    catch (Exception ex)
                    {
                        result.FailedFiles.Add($"{fileToSync.Name}: {ex.Message}");
                        Console.WriteLine($"[FrameService] Failed to download {fileToSync.Name}: {ex.Message}");
                    }
                }

                OnProgressChanged("Selesai!", 100, 100);
                result.Success = true;
                result.Message = totalFiles > 0
                    ? $"Berhasil mengunduh {result.DownloadedFiles.Count} file baru"
                    : "Semua frame sudah up-to-date!";

                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"Error: {ex.Message}\nStack: {ex.StackTrace}";
                Console.WriteLine($"[FrameService] Error: {ex.Message}");
                Console.WriteLine($"[FrameService] Stack trace: {ex.StackTrace}");
                return result;
            }
        }

        /// <summary>
        /// Get list of local files with their metadata for sync
        /// </summary>
        private List<LocalFileInfo> GetLocalFilesList()
        {
            var localFiles = new List<LocalFileInfo>();

            if (!Directory.Exists(_framesPath))
                return localFiles;

            var files = Directory.GetFiles(_framesPath);

            foreach (var filePath in files)
            {
                try
                {
                    var fileInfo = new FileInfo(filePath);
                    var fileName = Path.GetFileName(filePath);

                    localFiles.Add(new LocalFileInfo
                    {
                        Name = fileName,
                        Size = fileInfo.Length,
                        LastModified = fileInfo.LastWriteTimeUtc
                    });
                }
                catch
                {
                    // Skip files that can't be accessed
                }
            }

            return localFiles;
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
        /// Get all ACTIVE frames from server and match with local files
        /// ONLY returns frames that exist locally AND are active on server
        /// </summary>
        public async Task<List<LocalFrame>> GetLocalFramesAsync()
        {
            var frames = new List<LocalFrame>();

            try
            {
                // Step 1: Get ACTIVE frames from backend
                Console.WriteLine("[FrameService] Fetching active frames from server...");
                var response = await _httpClient.GetAsync($"{_baseUrl}?includeInactive=false");

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"[FrameService] Failed to fetch active frames: {response.StatusCode}");
                    // Fallback to local-only mode
                    return GetLocalFrames();
                }

                var content = await response.Content.ReadAsStringAsync();
                var apiResponse = JsonSerializer.Deserialize<ApiResponse>(content, _jsonOptions);

                if (apiResponse?.Data == null || apiResponse.Data.Count == 0)
                {
                    Console.WriteLine("[FrameService] No active frames found on server");
                    return frames;
                }

                Console.WriteLine($"[FrameService] Found {apiResponse.Data.Count} active frames on server");

                // Step 2: Build set of active frame filenames
                var activeFrameImages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var frame in apiResponse.Data)
                {
                    if (!string.IsNullOrEmpty(frame.ImageUrl))
                    {
                        var imageName = Path.GetFileName(frame.ImageUrl);
                        activeFrameImages.Add(imageName);
                        Console.WriteLine($"[FrameService] Active frame image: {imageName}");
                    }
                }

                // Step 3: Check local files and only include those that match active frames
                if (!Directory.Exists(_framesPath))
                {
                    Console.WriteLine("[FrameService] Frames directory does not exist");
                    return frames;
                }

                var imageFiles = Directory.GetFiles(_framesPath, "*.png")
                    .Concat(Directory.GetFiles(_framesPath, "*.jpg"))
                    .Concat(Directory.GetFiles(_framesPath, "*.jpeg"));

                foreach (var imagePath in imageFiles)
                {
                    var imageFileName = Path.GetFileName(imagePath);

                    // ONLY include if this image belongs to an active frame
                    if (!activeFrameImages.Contains(imageFileName))
                    {
                        Console.WriteLine($"[FrameService] Skipping inactive/deleted frame: {imageFileName}");
                        continue;
                    }

                    var fileName = Path.GetFileNameWithoutExtension(imagePath);
                    var metadataPath = Path.Combine(_framesPath, $"{fileName}.json");

                    if (File.Exists(metadataPath))
                    {
                        try
                        {
                            var metadata = JsonSerializer.Deserialize<FrameMetadata>(
                                File.ReadAllText(metadataPath), _jsonOptions);

                            if (metadata != null)
                            {
                                frames.Add(new LocalFrame
                                {
                                    Name = metadata.Name ?? fileName,
                                    ImagePath = imagePath,
                                    MetadataPath = metadataPath,
                                    Metadata = metadata
                                });
                                Console.WriteLine($"[FrameService] Loaded active frame: {metadata.Name}");
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[FrameService] Failed to parse metadata for {fileName}: {ex.Message}");
                        }
                    }
                }

                Console.WriteLine($"[FrameService] Total active frames loaded: {frames.Count}");
                return frames;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[FrameService] Error fetching active frames: {ex.Message}");
                // Fallback to local-only mode
                return GetLocalFrames();
            }
        }

        /// <summary>
        /// Get all local frames (OLD METHOD - now private, used as fallback only)
        /// This does NOT filter by active status
        /// </summary>
        private List<LocalFrame> GetLocalFrames()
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
                            File.ReadAllText(metadataPath), _jsonOptions);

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
                var localFiles = GetLocalFilesList();

                var syncRequest = new SyncRequest { LocalFiles = localFiles };
                var jsonContent = JsonSerializer.Serialize(syncRequest, _jsonOptions);
                var httpContent = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync($"{_baseUrl}/sync", httpContent);

                if (!response.IsSuccessStatusCode)
                    return false;

                var content = await response.Content.ReadAsStringAsync();
                var syncResult = JsonSerializer.Deserialize<SyncApiResponse>(content, _jsonOptions);

                return syncResult?.Data?.IsUpToDate == false;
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
                Percentage = total > 0 ? (int)((current * 100.0) / total) : current
            });
        }
    }

    // ========== MODELS ==========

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

    // Sync request/response models
    public class SyncRequest
    {
        [JsonPropertyName("localFiles")]
        public List<LocalFileInfo> LocalFiles { get; set; } = new();
    }

    public class LocalFileInfo
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("lastModified")]
        public DateTime? LastModified { get; set; }

        [JsonPropertyName("size")]
        public long? Size { get; set; }
    }

    public class SyncApiResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("data")]
        public SyncData? Data { get; set; }
    }

    public class SyncData
    {
        [JsonPropertyName("filesToDownload")]
        public List<FileToSync> FilesToDownload { get; set; } = new();

        [JsonPropertyName("filesToDelete")]
        public List<string> FilesToDelete { get; set; } = new();

        [JsonPropertyName("totalFilesOnServer")]
        public int TotalFilesOnServer { get; set; }

        [JsonPropertyName("isUpToDate")]
        public bool IsUpToDate { get; set; }
    }

    public class FileToSync
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("reason")]
        public string Reason { get; set; } = "";

        [JsonPropertyName("updatedAt")]
        public DateTime? UpdatedAt { get; set; }

        [JsonPropertyName("size")]
        public long? Size { get; set; }
    }

    // Old models (keep for compatibility)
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
