using System;
using System.Linq;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Services.Cloud;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.Views.Components;

namespace Synesthesia_Audio.Views;

public class CloudFolderPickerPage : ContentPage
{
    private readonly ILogger<CloudFolderPickerPage> _logger;

    private readonly ICloudProvider _cloudProvider;
    private readonly WebDavConnection? _connection;
    private readonly Action<string> _onFolderSelected;
    private string _currentPath;
    private readonly ObservableCollection<CloudFileInfo> _directories = new();
    private readonly Label _pathLabel;
    private readonly Button _upButton;
    private readonly ActivityIndicator _loader;
    private readonly Button _selectButton;

    public CloudFolderPickerPage(ICloudProvider cloudProvider, WebDavConnection? connection, string startPath, Action<string> onFolderSelected, ILogger<CloudFolderPickerPage> logger)
{
    _logger = logger;
        _cloudProvider = cloudProvider;
        _connection = connection;
        _onFolderSelected = onFolderSelected;

        _currentPath = (startPath ?? string.Empty).Replace('\\', '/').Trim('/');

        Title = "Choose Cloud Folder";
        this.AppThemeBinding(ContentPage.BackgroundColorProperty, AppColors.BackgroundLight, AppColors.BackgroundDark);

        var cancelBtn = new ToolbarItem { Text = "Cancel" };
        cancelBtn.Clicked += async (_, _) =>
        {
            try { await Navigation.PopModalAsync(); }
            catch (Exception ex) { _logger.LogDebug(ex, "Closing the folder picker failed"); }
        };
        ToolbarItems.Add(cancelBtn);

        _pathLabel = new Label
        {
            FontAttributes = AppFonts.Bold,
            FontSize = AppFontSizes.PathLabel,
            LineBreakMode = LineBreakMode.MiddleTruncation,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.FillAndExpand
        }.AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        _upButton = GlassTheme.PillButton("\u2B06 Up", AppFontSizes.ButtonSmall, height: AppLayout.ButtonHeightSmall);
        _upButton.Clicked += OnUpClicked;

        _loader = new ActivityIndicator
        {
            IsRunning = false,
            IsVisible = false,
            HeightRequest = 30,
            WidthRequest = 30
        }
        .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);

        var collectionView = new CollectionView
        {
            // A blank pane reads as a failed load rather than an empty folder.
            EmptyView = new Label
            {
                Text = "This folder has no subfolders",
                FontSize = AppFontSizes.Body,
                HorizontalTextAlignment = TextAlignment.Center,
                HorizontalOptions = LayoutOptions.Center,
                Margin = new Thickness(0, 24, 0, 0)
            }
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
            ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Vertical),
            SelectionMode = SelectionMode.Single,
            ItemTemplate = new DataTemplate(() =>
            {
                var icon = new Label
                {
                    Text = "\uD83D\uDCC1",
                    FontSize = AppFontSizes.GroupTitle,
                    VerticalOptions = LayoutOptions.Center
                };

                var label = new Label
                {
                    VerticalOptions = LayoutOptions.Center,
                    FontSize = AppFontSizes.Subtitle,
                    LineBreakMode = LineBreakMode.TailTruncation
                }.AppThemeBinding(Label.TextColorProperty, AppColors.TextFormInputLight, AppColors.TextFormInputDark);
                label.SetBinding(Label.TextProperty, "Name");

                return new Border
                {
                    StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
                    Margin = new Thickness(16, 3),
                    Padding = new Thickness(14, 12),
                    Content = new HorizontalStackLayout
                    {
                        Spacing = 10,
                        Children = { icon, label }
                    }
                }.GlassSoft();
            })
        };
        collectionView.SelectionChanged += OnDirectorySelected;
        collectionView.ItemsSource = _directories;

        _selectButton = GlassTheme.PillButton("Select This Folder", AppFontSizes.Body, accent: true, height: AppLayout.ButtonHeightDefault);
        _selectButton.Clicked += OnSelectClicked;
        _selectButton.Margin = new Thickness(16, 10);

        var pathHeader = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            Margin = new Thickness(16, 4, 16, 8),
            Padding = AppLayout.PathHeaderPadding,
            Content = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Star)
                },
                ColumnSpacing = 8,
                Children =
                {
                    _upButton,
                    _pathLabel.Column(1)
                }
            }
        }.Glass();

        var content = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            },
            Children =
            {
                pathHeader.Row(0),

                new Grid
                {
                    Children = { collectionView, _loader }
                }.Row(1),

                _selectButton.Row(2)
            }
        };

        var backdrop = new GlassBackdrop();
        backdrop.AppThemeBinding(GlassBackdrop.IsDarkProperty, false, true);

        Content = new Grid
        {
            Children = { backdrop, content }
        };

        _ = LoadDirectoriesAsync();
    }

    private int _loadGeneration;

    private async Task LoadDirectoriesAsync()
    {
        var generation = Interlocked.Increment(ref _loadGeneration);
        var pathToLoad = _currentPath;

        _loader.IsRunning = true;
        _loader.IsVisible = true;
        _upButton.IsEnabled = !string.IsNullOrEmpty(pathToLoad);
        _pathLabel.Text = string.IsNullOrEmpty(pathToLoad) ? "Root ( / )" : "/" + pathToLoad;

        try
        {
            // Uses the connection captured on open, so browsing works before the user has saved the settings.
            var files = await _cloudProvider.ListFilesAsync(pathToLoad, _connection);
            if (generation != Volatile.Read(ref _loadGeneration)) return;

            var dirs = files.Where(f => f.IsDirectory).OrderBy(d => d.Name).ToList();

            _directories.Clear();
            foreach (var dir in dirs)
                _directories.Add(dir);
        }
        catch (Exception ex)
        {
            if (generation == Volatile.Read(ref _loadGeneration) && Handler != null)
                await DisplayAlert("Error", $"Failed to load folders: {ex.Message}", "OK");
        }
        finally
        {
            if (generation == Volatile.Read(ref _loadGeneration))
            {
                _loader.IsRunning = false;
                _loader.IsVisible = false;
            }
        }
    }

    private async void OnDirectorySelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not CloudFileInfo dir) return;
        if (sender is CollectionView cv) cv.SelectedItem = null;
        try
        {
            _currentPath = dir.Path.Replace('\\', '/').Trim('/');
            await LoadDirectoriesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Directory navigation failed");
        }
    }

    private async void OnUpClicked(object? sender, EventArgs e)
    {
        try
        {
            if (string.IsNullOrEmpty(_currentPath)) return;
            var normalized = _currentPath.Replace('\\', '/').TrimEnd('/');
            var lastSlash = normalized.LastIndexOf('/');
            _currentPath = lastSlash >= 0 ? normalized.Substring(0, lastSlash) : string.Empty;
            await LoadDirectoriesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Up navigation failed");
        }
    }

    private async void OnSelectClicked(object? sender, EventArgs e)
    {
        try
        {
            var resultPath = string.IsNullOrEmpty(_currentPath) ? "/" : "/" + _currentPath;
            _onFolderSelected(resultPath);
            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Folder selection failed");
        }
    }
}
