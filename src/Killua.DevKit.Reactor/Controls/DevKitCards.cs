using System.Numerics;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Animation;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Killua.DevKit.Reactor.Controls;

/// <summary>
/// High-level WinUI 3 Fluent layout blocks, setting cards, search bars, and feedback banners for Reactor pages.
/// </summary>
public static class DevKitCards
{
    /// <summary>
    /// Standard page header row with title, optional subtitle, optional refresh button, and optional trailing slot.
    /// </summary>
    public static Element PageHeader(
        string title,
        string? subtitle = null,
        string? refreshLabel = null,
        Action? onRefresh = null,
        Element? trailing = null)
    {
        Element left = string.IsNullOrWhiteSpace(subtitle)
            ? Title(title)
            : VStack(
                4,
                Title(title),
                Body(subtitle)
                    .Foreground(Theme.SecondaryText)
                    .TextWrapping(TextWrapping.WrapWholeWords));

        Element? right = trailing;
        if (right is null && !string.IsNullOrWhiteSpace(refreshLabel) && onRefresh is not null)
        {
            right = Button(
                    HStack(
                        6,
                        Icon(FontIcon("\uE72C", fontSize: 13)),
                        Body(refreshLabel)),
                    onRefresh)
                .AutomationName(refreshLabel)
                .VAlign(VerticalAlignment.Top);
        }

        if (right is null)
        {
            return left;
        }

        return Grid(
            columns: [GridSize.Star(), GridSize.Auto],
            rows: [GridSize.Auto],
            left.Grid(column: 0),
            right.VAlign(VerticalAlignment.Top).Grid(column: 1));
    }

    /// <summary>
    /// Renders a dismissible <see cref="InfoBarElement"/> when <paramref name="title"/> is non-empty.
    /// </summary>
    public static Element FeedbackInfoBar(
        string? title,
        string? detail = null,
        bool isSuccess = true,
        Action? onClose = null,
        string? actionLabel = null,
        Action? onAction = null) =>
        When(
            !string.IsNullOrWhiteSpace(title),
            () =>
            {
                var bar = InfoBar(title!, detail ?? string.Empty) with
                {
                    IsOpen = true,
                    IsClosable = onClose is not null,
                    ActionButtonContent = actionLabel
                };

                bar = isSuccess ? bar.Success() : bar.Warning();

                if (onClose is not null)
                {
                    bar = bar.Closed(onClose);
                }

                if (onAction is not null)
                {
                    bar = bar.ActionButtonClick(onAction);
                }

                return bar;
            });

    /// <summary>
    /// Renders a card-styled search, filter <see cref="ComboBoxElement"/>, and optional trailing summary pill toolbar.
    /// </summary>
    public static Element SearchFilterBar(
        string query,
        Action<string> onQueryChanged,
        string placeholder,
        string[]? filterOptions = null,
        int selectedFilter = 0,
        Action<int>? onFilterChanged = null,
        Element? trailing = null)
    {
        var hasFilters = filterOptions is { Length: > 0 } && onFilterChanged is not null;

        if (!hasFilters && trailing is null)
        {
            return Card(
                    TextBox(query, onQueryChanged, placeholderText: placeholder)
                        .AutomationName(placeholder)
                        .VAlign(VerticalAlignment.Center))
                .Padding(14, 12);
        }

        if (hasFilters && trailing is not null)
        {
            return Card(
                    Grid(
                        columns: [GridSize.Star(), GridSize.Px(180), GridSize.Auto],
                        rows: [GridSize.Auto],
                        TextBox(query, onQueryChanged, placeholderText: placeholder)
                            .AutomationName(placeholder)
                            .Margin(0, 0, 12, 0)
                            .VAlign(VerticalAlignment.Center)
                            .Grid(column: 0),
                        ComboBox(filterOptions!, selectedFilter, onFilterChanged!)
                            .AutomationName(filterOptions![0])
                            .HAlign(HorizontalAlignment.Stretch)
                            .VAlign(VerticalAlignment.Center)
                            .Margin(0, 0, 12, 0)
                            .Grid(column: 1),
                        trailing.VAlign(VerticalAlignment.Center).Grid(column: 2)))
                .Padding(14, 12);
        }

        if (hasFilters)
        {
            return Card(
                    Grid(
                        columns: [GridSize.Star(), GridSize.Px(180)],
                        rows: [GridSize.Auto],
                        TextBox(query, onQueryChanged, placeholderText: placeholder)
                            .AutomationName(placeholder)
                            .Margin(0, 0, 12, 0)
                            .VAlign(VerticalAlignment.Center)
                            .Grid(column: 0),
                        ComboBox(filterOptions!, selectedFilter, onFilterChanged!)
                            .AutomationName(filterOptions![0])
                            .HAlign(HorizontalAlignment.Stretch)
                            .VAlign(VerticalAlignment.Center)
                            .Grid(column: 1)))
                .Padding(14, 12);
        }

        return Card(
                Grid(
                    columns: [GridSize.Star(), GridSize.Auto],
                    rows: [GridSize.Auto],
                    TextBox(query, onQueryChanged, placeholderText: placeholder)
                        .AutomationName(placeholder)
                        .Margin(0, 0, 12, 0)
                        .VAlign(VerticalAlignment.Center)
                        .Grid(column: 0),
                    trailing!.VAlign(VerticalAlignment.Center).Grid(column: 1)))
            .Padding(14, 12);
    }

    /// <summary>
    /// Renders a standard Fluent settings card with an icon tile, title, description, optional metadata/expandable footer, and a <see cref="ToggleSwitchElement"/>.
    /// </summary>
    public static Element ToggleSettingCard(
        string iconGlyph,
        string title,
        string description,
        bool isOn,
        Action<bool> onToggled,
        string onContent = "",
        string offContent = "",
        bool isEnabled = true,
        Element? titleBadge = null,
        Element? metadataRow = null,
        Element? expandedContent = null)
    {
        var toggle = ToggleSwitch(isOn, onToggled, onContent: onContent, offContent: offContent)
            .AutomationName(title)
            .IsEnabled(isEnabled)
            .VAlign(VerticalAlignment.Center);

        return SettingCardCore(
            iconGlyph,
            highlighted: isOn,
            title,
            description,
            rightColumnWidth: GridSize.Auto,
            rightControl: toggle,
            titleBadge,
            metadataRow,
            expandedContent);
    }

    /// <summary>
    /// Renders a standard Fluent settings card with an icon tile, title, description, optional metadata/expandable footer, and a <see cref="ComboBoxElement"/>.
    /// </summary>
    public static Element ChoiceSettingCard(
        string iconGlyph,
        string title,
        string description,
        string[] options,
        int selectedIndex,
        Action<int> onSelectionChanged,
        bool highlighted = false,
        bool isEnabled = true,
        double comboWidth = 220,
        Element? titleBadge = null,
        Element? metadataRow = null,
        Element? expandedContent = null)
    {
        var combo = ComboBox(options, selectedIndex, onSelectionChanged)
            .AutomationName(title)
            .IsEnabled(isEnabled)
            .HAlign(HorizontalAlignment.Stretch)
            .VAlign(VerticalAlignment.Center);

        return SettingCardCore(
            iconGlyph,
            highlighted,
            title,
            description,
            rightColumnWidth: GridSize.Px(comboWidth),
            rightControl: combo,
            titleBadge,
            metadataRow,
            expandedContent);
    }

    /// <summary>
    /// Renders a standard Fluent action card with an icon tile, title, description, and a trailing action element.
    /// </summary>
    public static Element ActionCard(
        string iconGlyph,
        string title,
        string description,
        Element actionControl,
        bool highlighted = true,
        Element? titleBadge = null,
        Element? metadataRow = null) =>
        SettingCardCore(
            iconGlyph,
            highlighted,
            title,
            description,
            rightColumnWidth: GridSize.Auto,
            rightControl: actionControl.VAlign(VerticalAlignment.Center),
            titleBadge,
            metadataRow,
            expandedContent: null);

    private static BorderElement SettingCardCore(
        string iconGlyph,
        bool highlighted,
        string title,
        string description,
        GridSize rightColumnWidth,
        Element rightControl,
        Element? titleBadge,
        Element? metadataRow,
        Element? expandedContent)
    {
        Element titleRow = titleBadge is null
            ? BodyStrong(title)
            : HStack(
                8,
                BodyStrong(title).VAlign(VerticalAlignment.Center),
                titleBadge.VAlign(VerticalAlignment.Center));

        var centerChildren = metadataRow is null
            ? VStack(
                4,
                titleRow,
                Body(description)
                    .Foreground(Theme.SecondaryText)
                    .TextWrapping(TextWrapping.WrapWholeWords))
            : VStack(
                5,
                titleRow,
                Body(description)
                    .Foreground(Theme.SecondaryText)
                    .TextWrapping(TextWrapping.WrapWholeWords),
                metadataRow);

        var mainGrid = Grid(
            columns: [GridSize.Auto, GridSize.Star(), rightColumnWidth],
            rows: [GridSize.Auto],
            DevKitVisuals.IconTile(iconGlyph, highlighted)
                .VAlign(VerticalAlignment.Top)
                .Margin(0, 2, 14, 0)
                .Grid(column: 0),
            centerChildren
                .Margin(0, 0, 16, 0)
                .Grid(column: 1),
            rightControl
                .Grid(column: 2));

        Element inner = expandedContent is null
            ? mainGrid
            : VStack(10, mainGrid, expandedContent);

        return Card(inner)
            .CornerRadius(10)
            .Padding(16, 14)
            .InteractionStates(
                b => b.PointerOver(translation: new Vector3(0, -1f, 0)),
                Curve.Spring(0.85f, 0.2f));
    }
}
