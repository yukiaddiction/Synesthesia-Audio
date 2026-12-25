using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Maui.Markup;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Synesthesia_Audio.Styles;

namespace Synesthesia_Audio.Views.Components;

/// <summary>
/// Joined pill capsule for mutually exclusive choices (Age Scope, Storage Mode, Provider, Subtitle Mode, Log Level).
/// Visually fuses related options into one recessed well so choices clearly belong to the same control group.
/// </summary>
public sealed class GlassSegmentedControl : Border
{
    private readonly HorizontalStackLayout _host = new()
    {
        Spacing = 2,
        VerticalOptions = LayoutOptions.Center
    };

    private readonly List<(string Key, Button Button)> _items = new();
    private string? _activeKey;

    public GlassSegmentedControl(double itemHeight = 28, params (string Key, string Label, Action OnSelect)[] options)
    {
        StrokeShape = new RoundRectangle { CornerRadius = AppLayout.GlassPillRadius };
        Padding = new Thickness(3);
        HorizontalOptions = LayoutOptions.Start;
        VerticalOptions = LayoutOptions.Center;
        Content = _host;
        this.GlassRecessed();

        foreach (var (key, label, onSelect) in options)
        {
            var captured = onSelect;
            var btn = new Button
            {
                Text = label,
                FontSize = AppFontSizes.Caption,
                FontAttributes = AppFonts.Bold,
                HeightRequest = itemHeight,
                MinimumHeightRequest = itemHeight,
                MinimumWidthRequest = 0,
                Padding = new Thickness(12, 0),
                CornerRadius = (int)(itemHeight / 2),
                BorderWidth = 0
            };
            btn.Clicked += (_, _) => captured();
            _items.Add((key, btn));
            _host.Children.Add(btn);
        }

        ApplyStyles();
    }

    public void SetActive(string? activeKey)
    {
        _activeKey = activeKey;
        ApplyStyles();
    }

    public void SetAllEnabled(bool enabled)
    {
        IsEnabled = enabled;
        Opacity = enabled ? 1.0 : 0.45;
        foreach (var (_, btn) in _items)
            btn.IsEnabled = enabled;
    }

    public void UpdateLabel(string key, string label)
    {
        var match = _items.FirstOrDefault(i => string.Equals(i.Key, key, StringComparison.OrdinalIgnoreCase));
        if (match.Button != null)
            match.Button.Text = label;
    }

    private void ApplyStyles()
    {
        foreach (var (key, btn) in _items)
        {
            var isActive = !string.IsNullOrEmpty(_activeKey) &&
                           string.Equals(key, _activeKey, StringComparison.OrdinalIgnoreCase);

            btn.AppThemeBinding(
                VisualElement.BackgroundColorProperty,
                isActive ? AppColors.PrimaryLight : Colors.Transparent,
                isActive ? AppColors.PrimaryDark : Colors.Transparent);

            btn.AppThemeBinding(
                Button.TextColorProperty,
                isActive ? Colors.White : AppColors.TextSecondaryLight,
                isActive ? AppColors.TextPrimaryLight : AppColors.TextSecondaryDark);
        }
    }
}
