using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Services.Cloud;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

/// <summary>
/// WebDAV remote folder browser styled with the unified GlassScaffold sheet language (no native ToolbarItem drift).
/// </summary>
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

    public CloudFolderPickerPage(
        ICloudProvider cloudProvider,
        WebDavConnection? connection,
        string startPath,
        Action<string> onFolderSelected,
        ILogger<CloudFolderPickerPage> logger)
    {
        _logger = logger;
        _cloudProvider = cloudProvider;
        _connection = connection;
        _onFolderSelected = onFolderSelected;

        _currentPath = (startPath ?? string.Empty).Replace('\\', '/').Trim('/');

        Title = "Choose Cloud Folder";
        Shell.SetNavBarIsVisible(this, false);
        NavigationPage.SetHasNavigationBar(this, false);

        _pathLabel = new Label
        {
            FontAttributes = AppFonts.Bold,
            FontSize = AppFontSizes.BodyBold,
            LineBreakMode = LineBreakMode.MiddleTruncation,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Fill
        }.AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);

        _upButton = GlassTheme.PillButton("\u2B06 Up", AppFontSizes.ButtonSmall, height: AppLayout.ButtonHeightSmall);
        _upButton.Clicked += OnUpClicked;

        _loader = new ActivityIndicator
        {
            IsRunning = false,
            IsVisible = false,
            HeightRequest = 30,
            WidthRequest = 30,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        }
        .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark);

        var collectionView = new CollectionView
        {
            EmptyView = new Label
            {
                Text = "This folder has no subfolders",
                FontSize = AppFontSizes.Body,
                HorizontalTextAlignment = TextAlignment.Center,
                HorizontalOptions = LayoutOptions.Center,
                Margin = new Thickness(0, 24, 0, 0)
            }
            .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
            ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Vertical) { ItemSpacing = 6 },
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
                    FontSize = AppFontSizes.BodyBold,
                    LineBreakMode = LineBreakMode.TailTruncation
                }.AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark);
                label.SetBinding(Label.TextProperty, "Name");

                var chevron = new Label
                {
                    Text = "\u203A",
                    FontSize = AppFontSizes.GroupTitle,
                    VerticalOptions = LayoutOptions.Center
                }.AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark);

                return new Border
                {
                    StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
                    Padding = new Thickness(14, 10),
                    Content = new Grid
                    {
                        ColumnDefinitions = Columns.Define(Auto, Star, Auto),
                        ColumnSpacing = 10,
                        Children = { icon.Column(0), label.Column(1), chevron.Column(2) }
                    }
                }.GlassSoft();
            })
        };
        collectionView.SelectionChanged += OnDirectorySelected;
        collectionView.ItemsSource = _directories;

        var cancelButton = GlassTheme.PillButton("Cancel", AppFontSizes.BodyBold, accent: false, height: AppLayout.ButtonHeightDefault);
        cancelButton.Clicked += async (_, _) =>
        {
            try { await Navigation.PopModalAsync(); }
            catch (Exception ex) { _logger.LogDebug(ex, "Closing the folder picker failed"); }
        };

        _selectButton = GlassTheme.PillButton("Select This Folder", AppFontSizes.BodyBold, accent: true, height: AppLayout.ButtonHeightDefault);
        _selectButton.Clicked += OnSelectClicked;

        var pathHeader = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassChipRadius },
            Padding = AppLayout.PathHeaderPadding,
            Content = new Grid
            {
                ColumnDefinitions = Columns.Define(Auto, Star),
                ColumnSpacing = 10,
                Children = { _upButton.Column(0), _pathLabel.Column(1) }
            }
        }.GlassRecessed();

        var footerActions = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Star),
            ColumnSpacing = 12,
            Children = { cancelButton.Column(0), _selectButton.Column(1) }
        };

        var sheet = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassSheetRadius },
            MaximumWidthRequest = 620,
            HorizontalOptions = LayoutOptions.Fill,
            Margin = new Thickness(16, 4, 16, 16),
            Padding = new Thickness(16),
            Content = new Grid
            {
                RowDefinitions = Rows.Define(Auto, Star, Auto),
                RowSpacing = 12,
                Children =
                {
                    pathHeader.Row(0),
                    new Grid { Children = { collectionView, _loader } }.Row(1),
                    footerActions.Row(2)
                }
            }
        }.Glass(strong: true, elevated: true);

        var scaffold = new GlassScaffold("Choose Cloud Folder", "Browse your WebDAV library path", back: true, menu: false, showSidebar: false);
        scaffold.SetBody(sheet);
        Content = scaffold;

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
