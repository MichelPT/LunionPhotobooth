using PhotoboothApp.Views.PhotoSession;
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

namespace PhotoboothApp.Views.SelectFrame
{
    // Converter to highlight selected category
    public class CategoryMatchConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length == 2 && values[0] is string category && values[1] is string selected)
            {
                return category == selected ? Colors.White : Colors.White;
            }
            return Colors.White;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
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
            LoadFrames();
            
            // Enable touch scrolling
            this.IsManipulationEnabled = true;
        }

        private void SelectFrameView_Loaded(object sender, RoutedEventArgs e)
        {
            // Subscribe to session timer
            SessionManager.TimerTick += OnSessionTimerTick;
            OnSessionTimerTick(SessionManager.GetRemainingTime());
            
            // Enable touch manipulation on ScrollViewer
            if (FrameScrollViewer != null)
            {
                FrameScrollViewer.IsManipulationEnabled = true;
            }
        }

        private void SelectFrameView_Unloaded(object sender, RoutedEventArgs e)
        {
            // Unsubscribe from session timer
            SessionManager.TimerTick -= OnSessionTimerTick;
        }

        private void OnSessionTimerTick(TimeSpan remainingTime)
        {
            Dispatcher.Invoke(() =>
            {
                if (SessionTimerText != null)
                {
                    SessionTimerText.Text = remainingTime.ToString(@"mm\:ss");
                }
            });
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
                // Cycle through folders if more than 4 categories
                int folderNum = (categoryIndex % 4) + 1;
                FolderBackgroundPath = $"/Assets/SelectFrameView/Folder{folderNum}.png";
            }
            else
            {
                FolderBackgroundPath = "/Assets/SelectFrameView/Folder1.png";
            }
        }

        private void LoadFrames()
        {
            // Use absolute path for deployment compatibility
            var framesDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Frames");

            if (!Directory.Exists(framesDirectory))
            {
                MessageBox.Show($"Frames directory not found: {framesDirectory}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var jsonFiles = Directory.GetFiles(framesDirectory, "*.json");

            if (jsonFiles.Length == 0)
            {
                MessageBox.Show("No frames found. Please download frames from the server.",
                    "Information", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            foreach (var jsonFile in jsonFiles)
            {
                try
                {
                    string jsonContent = File.ReadAllText(jsonFile);
                    var metadata = JsonSerializer.Deserialize<FrameMetadata>(jsonContent,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (metadata?.Type != null)
                    {
                        string baseName = Path.GetFileNameWithoutExtension(jsonFile);

                        // FIXED: Use absolute file path instead of pack URI
                        string imageFilePath = Path.Combine(framesDirectory, $"{baseName}.png");

                        // Check if image file exists
                        if (!File.Exists(imageFilePath))
                        {
                            // Try other extensions
                            imageFilePath = Path.Combine(framesDirectory, $"{baseName}.jpg");
                            if (!File.Exists(imageFilePath))
                            {
                                imageFilePath = Path.Combine(framesDirectory, $"{baseName}.jpeg");
                                if (!File.Exists(imageFilePath))
                                {
                                    continue; // Skip this frame if no image found
                                }
                            }
                        }

                        // FIXED: Load image from file system (works in deployed apps)
                        var image = LoadImageFromFile(imageFilePath);
                        if (image == null)
                        {
                            continue; // Skip if image loading failed
                        }

                        string category = $"{metadata.Type.ToUpper()}";

                        // FIXED: Use absolute path for JSON
                        string absoluteJsonPath = Path.GetFullPath(jsonFile);

                        _allFrames.Add(new FrameModel
                        {
                            ThumbnailPath = image,
                            TemplatePath = image,
                            LayoutPath = absoluteJsonPath,
                            ImageFilePath = imageFilePath,
                            Category = category
                        });
                    }
                }
                catch (Exception ex)
                {
                    // Log but don't stop loading other frames
                    System.Diagnostics.Debug.WriteLine($"Error loading frame {Path.GetFileName(jsonFile)}: {ex.Message}");
                }
            }

            if (_allFrames.Count == 0)
            {
                MessageBox.Show("No valid frames could be loaded. Please check the frames directory.",
                    "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            LoadCategories();
            FilterFrames();
        }

        /// <summary>
        /// Load image from file system - works for deployed apps
        /// </summary>
        private BitmapImage? LoadImageFromFile(string filePath)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad; // Load immediately
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache; // Don't cache
                bitmap.UriSource = new Uri(filePath, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze(); // Freeze for cross-thread access
                return bitmap;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to load image {filePath}: {ex.Message}");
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

            // Set first category as default
            if (Categories.Count > 0)
            {
                SelectedCategory = Categories[0];
            }
        }

        private void FilterFrames()
        {
            FilteredFrames.Clear();
            _selectedFrame = null;
            SelectButtonVisibility = Visibility.Collapsed;

            // Only show frames from selected category (no "All Frame" option)
            var framesToShow = string.IsNullOrEmpty(SelectedCategory)
                ? Enumerable.Empty<FrameModel>()
                : _allFrames.Where(f => f.Category == SelectedCategory);

            foreach (var frame in framesToShow)
            {
                frame.IsSelected = false;
                FilteredFrames.Add(frame);
            }
        }

        private void CategoryButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string category)
            {
                SelectedCategory = category;
            }
          
            e.Handled = true; // ✅ Prevent event bubbling
        }

        // ✅ Touch event handler for category buttons
        private void CategoryButton_TouchDown(object sender, TouchEventArgs e)
     {
          CategoryButton_Click(sender, e); // Reuse click logic
      e.Handled = true; // Prevent double-firing
 }

        private void Frame_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is FrameModel clickedFrame)
            {
                foreach (var frame in _allFrames)
                {
                    frame.IsSelected = false;
                }

                clickedFrame.IsSelected = true;
                _selectedFrame = clickedFrame;
                SelectButtonVisibility = Visibility.Visible;
    
   e.Handled = true; // ✅ Prevent event bubbling
   }
  }

        // ✅ Touch event handler for frame selection
     private void Frame_TouchDown(object sender, TouchEventArgs e)
  {
    if ((sender as FrameworkElement)?.DataContext is FrameModel clickedFrame)
            {
    foreach (var frame in _allFrames)
            {
     frame.IsSelected = false;
       }

clickedFrame.IsSelected = true;
    _selectedFrame = clickedFrame;
  SelectButtonVisibility = Visibility.Visible;
         }
    
   e.Handled = true; // Prevent double-firing
 }

        private void SelectButton_Click(object sender, RoutedEventArgs e)
      {
      if (_selectedFrame != null && NavigationService != null)
    {
    // ✅ Store selected frame information in SessionManager
         SessionManager.SelectedFrameName = Path.GetFileNameWithoutExtension(_selectedFrame.ImageFilePath);
       SessionManager.SelectedFrameCategory = _selectedFrame.Category;
  SessionManager.SelectedFramePath = _selectedFrame.ImageFilePath;
       
         // Add frame to frames used list
    var framesUsed = new List<string>();
       if (!string.IsNullOrEmpty(_selectedFrame.ImageFilePath))
       {
       framesUsed.Add(Path.GetFileNameWithoutExtension(_selectedFrame.ImageFilePath));
      }
          SessionManager.FramesUsed = framesUsed;

       NavigationService.Navigate(new PhotoSessionView(_selectedFrame));
     }
       
  e.Handled = true; // ✅ Prevent event bubbling
        }

        // ✅ Touch event handler for select button
   private void SelectButton_TouchDown(object sender, TouchEventArgs e)
        {
    SelectButton_Click(sender, e); // Reuse click logic
      e.Handled = true; // Prevent double-firing
        }

        private void FrameScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // Enable horizontal scrolling with mouse wheel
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
            _allFrames.Clear();
            FilteredFrames.Clear();
            Categories.Clear();
            LoadFrames();
        }
    }
}