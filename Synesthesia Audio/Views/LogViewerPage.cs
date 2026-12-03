using CommunityToolkit.Maui.Markup;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.ViewModels;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

public class LogViewerPage : ContentPage
{
    private readonly LogViewerViewModel _viewModel;
    private readonly CollectionView _logList;
    private readonly ILogger<LogViewerPage> _logger;

    public LogViewerPage(LogViewerViewModel viewModel, ILogger<LogViewerPage> logger)
    {
        _logger = logger;
        BindingContext = _viewModel = viewModel;

        this.Bind(ContentPage.TitleProperty, nameof(LogViewerViewModel.Title));
        Shell.SetNavBarIsVisible(this, false);

        var scaffold = new GlassScaffold("Application Logs", "Tail or full diagnostics", back: true);

        scaffold.Actions.Add(GlassTheme.IconButton("\u21BB", AppFontSizes.ButtonLarge)
            .Bind(Button.CommandProperty, nameof(LogViewerViewModel.RefreshCommand))
            .Invoke(b => b.AutomationId = "RefreshLogsButton")
            .Invoke(b => SemanticProperties.SetDescription(b, "Refresh logs")));

        scaffold.Actions.Add(GlassTheme.IconButton("\uD83D\uDCC2", AppFontSizes.SmallText)
            .Bind(Button.CommandProperty, nameof(LogViewerViewModel.OpenFileCommand))
            .Invoke(b => b.AutomationId = "OpenLogFileButton")
            .Invoke(b => SemanticProperties.SetDescription(b, "Open log file")));

        scaffold.Actions.Add(GlassTheme.IconButton("\uD83D\uDCCB", AppFontSizes.SmallText)
            .Bind(Button.CommandProperty, nameof(LogViewerViewModel.CopyCommand))
            .Invoke(b => b.AutomationId = "CopyLogsButton")
            .Invoke(b => SemanticProperties.SetDescription(b, "Copy logs")));

        var busy = new ActivityIndicator { HeightRequest = 22, WidthRequest = 22, VerticalOptions = LayoutOptions.Center }
            .AppThemeBinding(ActivityIndicator.ColorProperty, AppColors.PrimaryLight, AppColors.PrimaryDark)
            .Bind(ActivityIndicator.IsRunningProperty, nameof(LogViewerViewModel.IsBusy))
            .Bind(VisualElement.IsVisibleProperty, nameof(LogViewerViewModel.IsBusy));

        var modeToggle = GlassTheme.PillButton(string.Empty, AppFontSizes.SmallText, height: 34)
            .Bind(Button.TextProperty, nameof(LogViewerViewModel.ModeLabel))
            .Bind(Button.CommandProperty, nameof(LogViewerViewModel.ToggleModeCommand))
            .Invoke(b => b.HorizontalOptions = LayoutOptions.Start);

        var levelPicker = new Picker
        {
            ItemsSource = LogViewerViewModel.LevelOptions,
            HeightRequest = 34,
            WidthRequest = 100
        }
        .Bind(Picker.SelectedItemProperty, nameof(LogViewerViewModel.SelectedLevel), BindingMode.TwoWay)
        .AppThemeBinding(Picker.TextColorProperty, AppColors.TextFormInputLight, AppColors.TextFormInputDark)
        .AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.GlassFillSoftLight, AppColors.GlassFillSoftDark)
        .Invoke(p => SemanticProperties.SetDescription(p, "Filter log level"));

        var jumpBottom = GlassTheme.PillButton("Bottom", AppFontSizes.Caption, height: 34)
            .Invoke(b => SemanticProperties.SetDescription(b, "Scroll to latest log line"));

        var searchBar = new SearchBar
        {
            Placeholder = "Filter logs...",
            BackgroundColor = Colors.Transparent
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
        }.Glass();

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
            MaximumWidthRequest = AppBreakpoints.ReaderMaxWidth,
            Content = _logList
        }.GlassDeep();

        var controls = new FlexLayout
        {
            Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap,
            Direction = Microsoft.Maui.Layouts.FlexDirection.Row,
            AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center,
            Children =
            {
                modeToggle.Invoke(v => v.Margin = new Thickness(0, 0, 8, 4)),
                levelPicker.Invoke(v => v.Margin = new Thickness(0, 0, 8, 4)),
                jumpBottom.Invoke(v => v.Margin = new Thickness(0, 0, 8, 4)),
                busy
            }
        };

        var body = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Auto, Star),
            Padding = new Thickness(16, 0, 16, 16),
            RowSpacing = AppLayout.SpacingLarge,
            Children =
            {
                controls.Row(0),
                searchPill.Row(1),
                logPanel.Row(2)
            }
        };

        scaffold.SetBody(body);
        Content = scaffold;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _viewModel.LoadTailAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LogViewerPage OnAppearing error");
        }
    }
}
