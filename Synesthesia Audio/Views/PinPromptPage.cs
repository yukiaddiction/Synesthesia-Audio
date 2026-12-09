using CommunityToolkit.Maui.Markup;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Core;
using Synesthesia_Audio.Styles;
using Synesthesia_Audio.Views.Components;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace Synesthesia_Audio.Views;

/// <summary>
/// Masked modal PIN prompt used for R-18 shelf protection when native biometrics are disabled or unavailable.
/// </summary>
public sealed class PinPromptPage : ContentPage
{
    private readonly TaskCompletionSource<string?> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Entry _pinEntry;
    private readonly Entry? _confirmEntry;
    private readonly Label _errorLabel;
    private readonly bool _requireConfirmation;
    private int _completed;

    public PinPromptPage(string title, string message, bool requireConfirmation = false)
    {
        _requireConfirmation = requireConfirmation;
        Title = title;
        Shell.SetNavBarIsVisible(this, false);

        _pinEntry = GlassTheme.FormEntry(string.Empty, "4-12 digit PIN")
            .Invoke(e =>
            {
                e.IsPassword = true;
                e.Keyboard = Keyboard.Numeric;
                e.MaxLength = 12;
                e.ReturnType = requireConfirmation ? ReturnType.Next : ReturnType.Done;
                SemanticProperties.SetDescription(e, "PIN");
            });

        if (requireConfirmation)
        {
            _confirmEntry = GlassTheme.FormEntry(string.Empty, "Confirm PIN")
                .Invoke(e =>
                {
                    e.IsPassword = true;
                    e.Keyboard = Keyboard.Numeric;
                    e.MaxLength = 12;
                    e.ReturnType = ReturnType.Done;
                    SemanticProperties.SetDescription(e, "Confirm PIN");
                });
            _pinEntry.Completed += (_, _) => _confirmEntry.Focus();
            _confirmEntry.Completed += OnConfirmClicked;
        }
        else
        {
            _pinEntry.Completed += OnConfirmClicked;
        }

        _errorLabel = new Label
        {
            FontSize = AppFontSizes.Caption,
            IsVisible = false
        }.AppThemeBinding(Label.TextColorProperty, AppColors.DangerTextLight, AppColors.DangerTextDark);

        var fields = new VerticalStackLayout
        {
            Spacing = AppLayout.SpacingMedium,
            Children =
            {
                new Label { Text = message, FontSize = AppFontSizes.Body }
                    .AppThemeBinding(Label.TextColorProperty, AppColors.TextSecondaryLight, AppColors.TextSecondaryDark),
                GlassTheme.FormLabel(requireConfirmation ? "New PIN" : "PIN"),
                _pinEntry
            }
        };

        if (_confirmEntry != null)
        {
            fields.Children.Add(GlassTheme.FormLabel("Confirm PIN"));
            fields.Children.Add(_confirmEntry);
        }

        fields.Children.Add(_errorLabel);

        var actions = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Star),
            ColumnSpacing = AppLayout.SpacingSection,
            Margin = new Thickness(0, 8, 0, 0),
            Children =
            {
                new Button { Text = "Cancel", HeightRequest = AppLayout.ButtonHeightDefault, CornerRadius = 22, BorderWidth = 1 }
                    .Column(0)
                    .AppThemeBinding(Button.TextColorProperty, AppColors.DangerTextLight, AppColors.DangerTextDark)
                    .AppThemeBinding(VisualElement.BackgroundColorProperty, AppColors.DangerBgLight, AppColors.DangerBgDark)
                    .AppThemeBinding(Button.BorderColorProperty, Colors.Transparent, Colors.Transparent)
                    .Invoke(btn => btn.Clicked += OnCancelClicked),

                GlassTheme.PillButton(requireConfirmation ? "Save PIN" : "Unlock", AppFontSizes.BodyBold, accent: true, height: AppLayout.ButtonHeightDefault)
                    .Column(1)
                    .Invoke(btn => btn.Clicked += OnConfirmClicked)
            }
        };

        fields.Children.Add(actions);

        var sheet = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassSheetRadius },
            MaximumWidthRequest = 420,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            Padding = new Thickness(22),
            Margin = new Thickness(16),
            Content = fields
        }.Glass(strong: true, elevated: true);

        var scaffold = new GlassScaffold(title, back: false, menu: false, showSidebar: false);
        scaffold.SetBody(sheet);
        Content = scaffold;
    }

    public Task<string?> ResultTask => _result.Task;

    protected override void OnAppearing()
    {
        base.OnAppearing();
        MainThread.BeginInvokeOnMainThread(() => _pinEntry.Focus());
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync(null);
        return true;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _result.TrySetResult(null);
    }

    private async void OnCancelClicked(object? sender, EventArgs e)
    {
        await CloseAsync(null);
    }

    private async void OnConfirmClicked(object? sender, EventArgs e)
    {
        var pin = _pinEntry.Text?.Trim() ?? string.Empty;
        if (!PinHasher.IsValidPin(pin))
        {
            ShowError("PIN must be 4 to 12 digits.");
            return;
        }

        if (_requireConfirmation)
        {
            var confirm = _confirmEntry?.Text?.Trim() ?? string.Empty;
            if (!string.Equals(pin, confirm, StringComparison.Ordinal))
            {
                ShowError("PINs do not match.");
                return;
            }
        }

        await CloseAsync(pin);
    }

    private void ShowError(string message)
    {
        _errorLabel.Text = message;
        _errorLabel.IsVisible = true;
    }

    private async Task CloseAsync(string? value)
    {
        if (Interlocked.Exchange(ref _completed, 1) != 0) return;
        _result.TrySetResult(value);
        try
        {
            if (Navigation.ModalStack.Count > 0)
                await Navigation.PopModalAsync();
        }
        catch
        {
            // Modal was already dismissed by the platform.
        }
    }
}
