using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PhotoboothApp.Extensions;
using PhotoboothApp.Views.PhotoSession;

namespace PhotoboothApp.Views.SelectFrame
{
    public class CategoryMatchConverter : IMultiValueConverter
    {
        public object Convert(
            object[] values,
            Type targetType,
            object parameter,
            CultureInfo culture
        )
        {
            if (values.Length == 2 && values[0] is string category && values[1] is string selected)
            {
                return category == selected ? Colors.White : Colors.White;
            }
            return Colors.White;
        }

        public object[] ConvertBack(
            object value,
            Type[] targetTypes,
            object parameter,
            CultureInfo culture
        )
        {
            throw new NotImplementedException();
        }
    }

    public class FrameModel : INotifyPropertyChanged
    {
        public BitmapImage? ThumbnailPath { get; set; }
        public BitmapImage? TemplatePath { get; set; }
        public string? LayoutPath { get; set; }
        public string? Category { get; set; }

        // Store the actual image file path for reference
        public string? ImageFilePath { get; set; }

        private bool _isSelected;
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class FrameMetadata
    {
        public string? Type { get; set; }
    }

    public partial class SelectFrameView : Page, INotifyPropertyChanged
    {
        private readonly List<FrameModel> _allFrames = new();
        private FrameModel? _selectedFrame;

        public ObservableCollection<string> Categories { get; set; } = new();
        public ObservableCollection<FrameModel> FilteredFrames { get; set; } = new();

        // ✅ NEW: Track loaded images for cleanup
        private readonly List<WeakReference<BitmapImage>> _loadedImages = new();

        private string _selectedCategory = "";
        public string SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                _selectedCategory = value;
                OnPropertyChanged(nameof(SelectedCategory));
                UpdateFolderBackground();
                FilterFrames();
            }
        }

        private string _folderBackgroundPath = "/Assets/SelectFrameView/Folder1.png";
        public string FolderBackgroundPath
        {
            get => _folderBackgroundPath;
            set
            {
                _folderBackgroundPath = value;
                OnPropertyChanged(nameof(FolderBackgroundPath));
            }
        }

        private Visibility _selectButtonVisibility = Visibility.Collapsed;
        public Visibility SelectButtonVisibility
        {
            get => _selectButtonVisibility;
            set
            {
                _selectButtonVisibility = value;
                OnPropertyChanged(nameof(SelectButtonVisibility));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public SelectFrameView()
        {
            InitializeComponent();
            DataContext = this;
            this.Loaded += SelectFrameView_Loaded;
            this.Unloaded += SelectFrameView_Unloaded;

            this.LogInfo("SelectFrameView created");

            this.IsManipulationEnabled = true;
            LoadFrames();
        }

        private void SelectFrameView_Loaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("🖼️ SelectFrameView loading...");
            this.LogSessionEvent("PageLoaded", "SelectFrameView");

            try
            {
                SessionManager.TimerTick += OnSessionTimerTick;
                OnSessionTimerTick(SessionManager.GetRemainingTime());
                this.LogInfo("✅ Subscribed to timer events");

                if (FrameScrollViewer != null)
                {
                    FrameScrollViewer.IsManipulationEnabled = true;
                    this.LogInfo("✅ Touch scrolling enabled");
                }

                this.LogInfo(
                    $"Loaded {FilteredFrames.Count} frames in category: {SelectedCategory}"
                );
                this.LogInfo($"Total categories: {Categories.Count}");
            }
            catch (Exception ex)
            {
                this.LogError("Error during SelectFrameView load", ex);
            }
        }

        private void SelectFrameView_Unloaded(object sender, RoutedEventArgs e)
        {
            this.LogInfo("SelectFrameView unloading...");

            try
            {
                SessionManager.TimerTick -= OnSessionTimerTick;
                this.LogInfo("✅ Unsubscribed from timer events");

                // ✅ NEW: Clear image references to allow GC
                foreach (var frame in _allFrames)
                {
                    frame.ThumbnailPath = null;
                    frame.TemplatePath = null;
                }

                FilteredFrames.Clear();
                _loadedImages.Clear();

                // Force garbage collection
                GC.Collect(2, GCCollectionMode.Forced, true);
                GC.WaitForPendingFinalizers();

                this.LogInfo("✅ Images cleared and GC invoked");
            }
            catch (Exception ex)
            {
                this.LogError("Error during unload", ex);
            }
        }

        private void OnSessionTimerTick(TimeSpan remainingTime)
        {
            try
            {
                Dispatcher.Invoke(() =>
                {
                    if (SessionTimerText != null)
                    {
                        SessionTimerText.Text = remainingTime.ToString(@"mm\:ss");
                    }
                });
            }
            catch (Exception ex)
            {
                this.LogError("Error updating timer display", ex);
            }
        }

        private void UpdateFolderBackground()
        {
            int categoryIndex = Categories.IndexOf(SelectedCategory);
            if (categoryIndex >= 0 && categoryIndex < 4)
            {
                FolderBackgroundPath = $"/Assets/SelectFrameView/Folder{categoryIndex + 1}.png";
            }
            else if (categoryIndex >= 4)
            {
                int folderNum = (categoryIndex % 4) + 1;
                FolderBackgroundPath = $"/Assets/SelectFrameView/Folder{folderNum}.png";
            }
            else
            {
                FolderBackgroundPath = "/Assets/SelectFrameView/Folder1.png";
            }

            this.LogInfo($"Folder background updated: {FolderBackgroundPath}");
        }

        private void LoadFrames()
        {
            this.LogInfo("🖼️ Loading frames from directory...");

            var framesDirectory = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Assets",
                "Frames"
            );
            this.LogInfo($"Frames directory: {framesDirectory}");

            if (!Directory.Exists(framesDirectory))
            {
                this.LogError($"Frames directory not found: {framesDirectory}");
                MessageBox.Show(
                    $"Frames directory not found: {framesDirectory}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
                return;
            }

            var jsonFiles = Directory.GetFiles(framesDirectory, "*.json");
            this.LogInfo($"Found {jsonFiles.Length} JSON files");

            if (jsonFiles.Length == 0)
            {
                this.LogWarning("No frames found in directory");
                MessageBox.Show(
                    "No frames found. Please download frames from the server.",
                    "Information",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
                return;
            }

            int loadedCount = 0;
            int failedCount = 0;

            foreach (var jsonFile in jsonFiles)
            {
                try
                {
                    string jsonContent = File.ReadAllText(jsonFile);
                    var metadata = JsonSerializer.Deserialize<FrameMetadata>(
                        jsonContent,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                    );

                    if (metadata?.Type != null)
                    {
                        string baseName = Path.GetFileNameWithoutExtension(jsonFile);
                        string imageFilePath = Path.Combine(framesDirectory, $"{baseName}.png");

                        if (!File.Exists(imageFilePath))
                        {
                            imageFilePath = Path.Combine(framesDirectory, $"{baseName}.jpg");
                            if (!File.Exists(imageFilePath))
                            {
                                imageFilePath = Path.Combine(framesDirectory, $"{baseName}.jpeg");
                                if (!File.Exists(imageFilePath))
                                {
                                    this.LogWarning($"No image found for frame: {baseName}");
                                    failedCount++;
                                    continue;
                                }
                            }
                        }

                        var image = LoadImageFromFile(imageFilePath);
                        if (image == null)
                        {
                            this.LogWarning($"Failed to load image: {imageFilePath}");
                            failedCount++;
                            continue;
                        }

                        string category = $"{metadata.Type.ToUpper()}";
                        string absoluteJsonPath = Path.GetFullPath(jsonFile);

                        _allFrames.Add(
                            new FrameModel
                            {
                                ThumbnailPath = image,
                                TemplatePath = image,
                                LayoutPath = absoluteJsonPath,
                                ImageFilePath = imageFilePath,
                                Category = category,
                            }
                        );

                        loadedCount++;
                    }
                }
                catch (Exception ex)
                {
                    this.LogWarning(
                        $"Error loading frame {Path.GetFileName(jsonFile)}: {ex.Message}"
                    );
                    failedCount++;
                }
            }

            this.LogInfo($"✅ Frame loading complete:");
            this.LogInfo($"   Loaded: {loadedCount} frames");
            if (failedCount > 0)
            {
                this.LogWarning($"   Failed: {failedCount} frames");
            }

            if (_allFrames.Count == 0)
            {
                this.LogError("No valid frames could be loaded");
                MessageBox.Show(
                    "No valid frames could be loaded. Please check the frames directory.",
                    "Warning",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
            }

            LoadCategories();
            FilterFrames();
        }

        private BitmapImage? LoadImageFromFile(string filePath)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();

                // ✅ CRITICAL FIX: Use OnDemand instead of OnLoad
                bitmap.CacheOption = BitmapCacheOption.OnDemand;
                bitmap.CreateOptions = BitmapCreateOptions.None;

                // ✅ CRITICAL FIX: Set decode pixel width to reduce memory
                // Thumbnails don't need full resolution
                bitmap.DecodePixelWidth = 400; // Adjust based on your UI needs

                bitmap.UriSource = new Uri(filePath, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();

                // ✅ NEW: Track loaded images
                _loadedImages.Add(new WeakReference<BitmapImage>(bitmap));

                return bitmap;
            }
            catch (Exception ex)
            {
                this.LogWarning($"Failed to load image {Path.GetFileName(filePath)}: {ex.Message}");
                return null;
            }
        }

        private void LoadCategories()
        {
            Categories.Clear();

            var distinctCategories = _allFrames
                .Select(f => f.Category)
                .Where(c => c != null)
                .Distinct()
                .OrderBy(c => c);

            foreach (var category in distinctCategories)
            {
                if (category != null)
                {
                    Categories.Add(category);
                }
            }

            this.LogInfo(
                $"📂 Loaded {Categories.Count} categories: {string.Join(", ", Categories)}"
            );

            if (Categories.Count > 0)
            {
                SelectedCategory = Categories[0];
                this.LogInfo($"Default category selected: {SelectedCategory}");
            }
        }

        private void FilterFrames()
        {
            // ✅ NEW: Clear previous filtered frames to release references
            var previousFrames = FilteredFrames.ToList();

            FilteredFrames.Clear();
            _selectedFrame = null;
            SelectButtonVisibility = Visibility.Collapsed;

            var framesToShow = string.IsNullOrEmpty(SelectedCategory)
                ? Enumerable.Empty<FrameModel>()
                : _allFrames.Where(f => f.Category == SelectedCategory);

            foreach (var frame in framesToShow)
            {
                frame.IsSelected = false;
                FilteredFrames.Add(frame);
            }

            // ✅ NEW: Force GC after category change if many frames were displayed
            if (previousFrames.Count > 10)
            {
                GC.Collect(1, GCCollectionMode.Optimized, false);
            }

            this.LogInfo(
                $"Filtered frames: {FilteredFrames.Count} frames in category '{SelectedCategory}'"
            );
        }

        private void CategoryButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string category)
            {
                this.LogUserAction("CategorySelected", category);
                this.LogInfo($"User selected category: {category}");
                SelectedCategory = category;
            }

            e.Handled = true;
        }

        private void CategoryButton_TouchDown(object sender, TouchEventArgs e)
        {
            this.LogUserAction("ButtonTouched", "CategoryButton");
            CategoryButton_Click(sender, e);
            e.Handled = true;
        }

        private void Frame_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is FrameModel clickedFrame)
            {
                this.LogUserAction(
                    "FrameSelected",
                    $"{clickedFrame.Category} - {Path.GetFileNameWithoutExtension(clickedFrame.ImageFilePath)}"
                );
                this.LogInfo($"User selected frame: {clickedFrame.ImageFilePath}");

                foreach (var frame in _allFrames)
                {
                    frame.IsSelected = false;
                }

                clickedFrame.IsSelected = true;
                _selectedFrame = clickedFrame;
                SelectButtonVisibility = Visibility.Visible;

                e.Handled = true;
            }
        }

        private void Frame_TouchDown(object sender, TouchEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is FrameModel clickedFrame)
            {
                this.LogUserAction(
                    "FrameTouched",
                    $"{clickedFrame.Category} - {Path.GetFileNameWithoutExtension(clickedFrame.ImageFilePath)}"
                );

                foreach (var frame in _allFrames)
                {
                    frame.IsSelected = false;
                }

                clickedFrame.IsSelected = true;
                _selectedFrame = clickedFrame;
                SelectButtonVisibility = Visibility.Visible;
            }

            e.Handled = true;
        }

        private void SelectButton_Click(object sender, RoutedEventArgs e)
        {
            this.LogUserAction("ButtonClicked", "SelectButton");

            if (_selectedFrame != null && NavigationService != null)
            {
                try
                {
                    string frameName = Path.GetFileNameWithoutExtension(
                        _selectedFrame.ImageFilePath
                    );
                    this.LogSessionEvent(
                        "FrameSelected",
                        $"Category: {_selectedFrame.Category}, Frame: {frameName}"
                    );
                    this.LogInfo($"✅ Frame selected for session:");
                    this.LogInfo($"   Category: {_selectedFrame.Category}");
                    this.LogInfo($"   Frame: {frameName}");
                    this.LogInfo($"   Path: {_selectedFrame.ImageFilePath}");

                    SessionManager.SelectedFrameName = frameName;
                    SessionManager.SelectedFrameCategory = _selectedFrame.Category;
                    SessionManager.SelectedFramePath = _selectedFrame.ImageFilePath;

                    var framesUsed = new List<string>();
                    if (!string.IsNullOrEmpty(_selectedFrame.ImageFilePath))
                    {
                        framesUsed.Add(frameName);
                    }
                    SessionManager.FramesUsed = framesUsed;

                    this.LogInfo("Navigating to PhotoSessionView");
                    NavigationService.Navigate(new PhotoSessionView(_selectedFrame));
                }
                catch (Exception ex)
                {
                    this.LogError("Failed to navigate to PhotoSessionView", ex);
                    MessageBox.Show(
                        $"Error navigating to photo session: {ex.Message}",
                        "Navigation Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                }
            }
            else
            {
                if (_selectedFrame == null)
                {
                    this.LogWarning("Select button clicked but no frame selected");
                }
                if (NavigationService == null)
                {
                    this.LogWarning("NavigationService is null");
                }
            }

            e.Handled = true;
        }

        private void SelectButton_TouchDown(object sender, TouchEventArgs e)
        {
            this.LogUserAction("ButtonTouched", "SelectButton");
            SelectButton_Click(sender, e);
            e.Handled = true;
        }

        private void FrameScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer)
            {
                scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset - e.Delta);
                e.Handled = true;
            }
        }

        /// <summary>
        /// Public method to reload frames (useful after downloading new frames)
        /// </summary>
        public void ReloadFrames()
        {
            this.LogInfo("🔄 Reloading frames...");

            _allFrames.Clear();
            FilteredFrames.Clear();
            Categories.Clear();
            LoadFrames();

            this.LogInfo("✅ Frames reloaded");
        }
    }
}
