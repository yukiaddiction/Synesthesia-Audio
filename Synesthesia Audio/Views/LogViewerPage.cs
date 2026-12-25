using System.ComponentModel;
using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

public class LogViewerPage : ContentPage
{
    private readonly LogViewerViewModel _viewModel;
    private readonly CollectionView _logList;
    private readonly GlassSegmentedControl _modeSegment;
    private readonly GlassSegmentedControl _levelSegment;
    private readonly ILogger<LogViewerPage> _logger;

    public LogViewerPage(LogViewerViewModel viewModel, ILogger<LogViewerPage> logger)
    {
        _logger = logger;
        BindingContext = _viewModel = viewModel;

        this.Bind(ContentPage.TitleProperty, nameof(LogViewerViewModel.Title));
        Shell.SetNavBarIsVisible(this, false);

        var scaffold = new GlassScaffold("Application Logs", "Redacted diagnostics (URLs & credentials stripped)", back: true);

        scaffold.Actions.Add(GlassTheme.IconButton("\u21BB", AppFontSizes.ButtonLarge, 34)
            .Bind(Button.CommandProperty, nameof(LogViewerViewModel.RefreshCommand))
            .Invoke(b => b.AutomationId = "RefreshLogsButton")
            .Invoke(b => SemanticProperties.SetDescription(b, "Refresh logs")));

        scaffold.Actions.Add(GlassTheme.IconButton("\uD83D\uDCC2", AppFontSizes.SmallText, 34)
            .Bind(Button.CommandProperty, nameof(LogViewerViewModel.OpenFileCommand))
            .Invoke(b => b.AutomationId = "OpenLogFileButton")
            .Invoke(b => SemanticProperties.SetDescription(b, "Open log file")));

        scaffold.Actions.Add(GlassTheme.IconButton("\uD83D\uDCCB", AppFontSizes.SmallText, 34)
            .Bind(Button.CommandProperty, nameof(LogViewerViewModel.CopyCommand))
            .Invoke(b => b.AutomationId = "CopyLogsButton")
            .Invoke(b => SemanticProperties.SetDescription(b, "Copy logs")));

        var busy = new ActivityIndicator { HeightRequest = 20, WidthRequest = 20, VerticalOptions = LayoutOptions.Center }
            .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
            .Bind(ActivityIndicator.IsRunningProperty, nameof(LogViewerViewModel.IsBusy))
            .Bind(VisualElement.IsVisibleProperty, nameof(LogViewerViewModel.IsBusy));

        _modeSegment = new GlassSegmentedControl(
            28,
            ("Tail", "Tail", () => { if (!_viewModel.ShowTailOnly) _viewModel.ToggleModeCommand.Execute(null); }),
            ("Full", "Full File", () => { if (_viewModel.ShowTailOnly) _viewModel.ToggleModeCommand.Execute(null); }));

        var levelOptions = LogViewerViewModel.LevelOptions
            .Select(lv => (lv, lv, (Action)(() => _viewModel.SelectedLevel = lv)))
            .ToArray();
        _levelSegment = new GlassSegmentedControl(28, levelOptions);

        var jumpBottom = GlassTheme.PillButton("\u2193 Bottom", AppFontSizes.Caption, height: 32)
            .Invoke(b =>
            {
                b.Padding = new Thickness(12, 0);
                SemanticProperties.SetDescription(b, "Scroll to latest log line");
            });

        var searchBar = new SearchBar
        {
            Placeholder = "Filter log lines\u2026",
            BackgroundColor = Colors.Transparent,
            HeightRequest = 38
        }
        .Bind(SearchBar.TextProperty, nameof(LogViewerViewModel.SearchText), BindingMode.TwoWay)
        .AppThemeBinding(SearchBar.TextColorProperty, AppColors.TextPrimaryLight, AppColors.TextPrimaryDark)
        .AppThemeBinding(SearchBar.PlaceholderColorProperty, AppColors.TextTertiaryLight, AppColors.TextSecondaryDark)
        .Invoke(s => SemanticProperties.SetDescription(s, "Search log lines"));

        var searchPill = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius },
            Padding = new Thickness(4, 0),
            Content = searchBar
        }.GlassRecessed();

        _logList = new CollectionView
        {
            EmptyView = new Label
            {
                Text = "No log lines match the current filter.",
                FontSize = AppFontSizes.Body,
                HorizontalTextAlignment = TextAlignment.Center,
                VerticalOptions = LayoutOptions.Center,
                TextColor = AppColors.TextSecondaryDark
            },
            ItemTemplate = new DataTemplate(() =>
                new Label
                {
                    FontFamily = AppFonts.Regular,
                    FontSize = AppFontSizes.Caption,
                    LineBreakMode = LineBreakMode.WordWrap
                }
                .Bind(Label.TextProperty, ".")
                .AppThemeBinding(Label.TextColorProperty, AppColors.TextPrimaryDark, AppColors.TextPrimaryDark))
        }
        .Bind(ItemsView.ItemsSourceProperty, nameof(LogViewerViewModel.LogLines));

        jumpBottom.Clicked += (_, _) =>
        {
            if (_viewModel.LogLines.Count > 0)
                _logList.ScrollTo(_viewModel.LogLines.Count - 1, position: ScrollToPosition.End, animate: false);
        };

        var logPanel = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(14),
            HorizontalOptions = LayoutOptions.Fill,
            Content = _logList
        }.GlassDeep();

        var controls = new FlexLayout
        {
            Wrap = FlexWrap.Wrap,
            Direction = FlexDirection.Row,
            AlignItems = FlexAlignItems.Center,
            Children =
            {
                _modeSegment.Margin(new Thickness(0, 0, 8, 6)),
                _levelSegment.Margin(new Thickness(0, 0, 8, 6)),
                jumpBottom.Margin(new Thickness(0, 0, 8, 6)),
                busy.Margin(new Thickness(0, 0, 0, 6))
            }
        };

        var toolbarCard = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassCardRadius },
            Padding = new Thickness(12, 10),
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                Children = { controls, searchPill }
            }
        }.Glass();

        var body = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Star),
            Padding = new Thickness(16, 4, 16, 16),
            MaximumWidthRequest = 920,
            HorizontalOptions = LayoutOptions.Fill,
            RowSpacing = AppLayout.SpacingLarge,
            Children =
            {
                toolbarCard.Row(0),
                logPanel.Row(1)
            }
        };

        scaffold.SetBody(body);
        Content = scaffold;

        SyncSegments();
    }

    private void SyncSegments()
    {
        _modeSegment.SetActive(_viewModel.ShowTailOnly ? "Tail" : "Full");
        _levelSegment.SetActive(_viewModel.SelectedLevel);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LogViewerViewModel.ShowTailOnly) or nameof(LogViewerViewModel.SelectedLevel))
            MainThread.BeginInvokeOnMainThread(SyncSegments);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        SyncSegments();

        try
        {
            await _viewModel.LoadTailAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LogViewerPage OnAppearing error");
        }
    }

    protected override void OnDisappearing()
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        base.OnDisappearing();
    }
}
