using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using PlatePeek.Core;

namespace PlatePeek.Windows;

public class InspectorWindow : Window
{
    private const float DockGap = 8;

    private readonly CaptureRouter router = new();
    private readonly Configuration config;
    private System.Numerics.Vector2 size;
    private float kofiButtonWidth;
    private float discordButtonWidth;
    private bool dockPending;
    private string favoriteName = "";

    private ResolvedPlateView? view => router.View;

    public bool Pinned
    {
        get => !router.Pinned;
        set => router.Pinned = !value;
    }

    public Action<ResolvedPlateView>? OnCopyPreset;
    public Action<ResolvedPlateView>? OnCopyText;
    public Action<ResolvedPlateView>? OnImportPortrait;
    public Func<bool>? IsBannerEditorOpen;
    public Action<ResolvedPlateView>? OnCopyLook;
    public Action? OnPasteLook;
    public Action<ResolvedPlateView>? OnImportDesign;
    public Func<bool>? IsDesignEditorOpen;
    public Action<ResolvedItem>? OnTryOn;
    public Func<IReadOnlyList<string>>? ListFavorites;
    public Action<string, ResolvedPlateView>? OnSaveFavorite;
    public Action<string>? OnLoadFavorite;
    public Action<string>? OnDeleteFavorite;

    public bool ShowSettings { get; set; }

    public InspectorWindow(Configuration config) : base("PlatePeek###PlatePeekInspector", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        this.config = config;
        this.SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new System.Numerics.Vector2(380, 300),
        };
    }

    public void SetSnapshot(ResolvedPlateView newView) => router.Accept(newView);

    public void Present(ResolvedPlateView newView)
    {
        router.Accept(newView);
        router.Show(newView);
        IsOpen = true;
    }

    public void RequestDock() => dockPending = true;

    public void OnPlateClosed() => IsOpen = false;

    public override void PreDraw()
    {
        Theme.PushWindow();
        Position = null;
        if (!Pinned && !dockPending)
            return;

        // Sticks to the plate: on its right, or on its left when that would run off screen.
        var addon = Services.GameGui.GetAddonByName("CharaCard");
        if (!addon.IsNull && addon.IsVisible)
        {
            var gap = DockGap * ImGuiHelpers.GlobalScale;
            var right = addon.X + addon.ScaledWidth + gap;
            var left = addon.X - gap - size.X;
            var fitsRight = right + size.X <= ImGuiHelpers.MainViewport.Size.X;
            Position = new System.Numerics.Vector2(fitsRight || left < 0 ? right : left, addon.Y);
            PositionCondition = ImGuiCond.Always;
        }
    }

    public override void PostDraw()
    {
        dockPending = false;
        Theme.PopWindow();
    }

    public override void Draw()
    {
        size = ImGui.GetWindowSize();
        using var colors = ImRaii.PushColor(ImGuiCol.FrameBg, Theme.Track)
            .Push(ImGuiCol.FrameBgHovered, Theme.Hover)
            .Push(ImGuiCol.CheckMark, Theme.Amber)
            .Push(ImGuiCol.Text, Theme.Bright)
            .Push(ImGuiCol.Button, Theme.Track)
            .Push(ImGuiCol.ButtonHovered, Theme.Hover)
            .Push(ImGuiCol.ButtonActive, Theme.Pressed)
            .Push(ImGuiCol.Header, Theme.Track)
            .Push(ImGuiCol.HeaderHovered, Theme.Hover)
            .Push(ImGuiCol.HeaderActive, Theme.Pressed)
            .Push(ImGuiCol.Tab, System.Numerics.Vector4.Zero)
            .Push(ImGuiCol.TabHovered, Theme.Hover)
            .Push(ImGuiCol.TabActive, Theme.Pressed)
            .Push(ImGuiCol.Separator, Theme.Track)
            .Push(ImGuiCol.PopupBg, Theme.Background);
        using var rounding = ImRaii.PushStyle(ImGuiStyleVar.FrameRounding, 5 * ImGuiHelpers.GlobalScale)
            .Push(ImGuiStyleVar.TabRounding, 5 * ImGuiHelpers.GlobalScale)
            .Push(ImGuiStyleVar.PopupRounding, 6 * ImGuiHelpers.GlobalScale);
        DrawHeader();
        if (ShowSettings)
            DrawSettings();

        if (!config.DiscordNoticeDismissed)
            DiscordNotice.Draw(
                config,
                "We now have a Discord!",
                "Help, ideas and release news for all of Vali's plugins.",
                "Join",
                ImGui.GetContentRegionAvail().X,
                markNew: false);

        if (view == null)
        {
            ImGui.TextColored(Theme.Muted, "No plate captured yet. Open someone's adventurer plate.");
            DrawFavorites();
            return;
        }

        var s = view.Snapshot;

        ImGui.TextColored(Theme.Bright, $"{s.Name} @ {s.WorldName}");
        ImGui.SameLine();
        ImGui.TextColored(Theme.Muted, $"Lv{s.Level} {view.JobName}" + (view.TitleName.Length > 0 ? $" <{view.TitleName}>" : ""));
        var style = ImGui.GetStyle();
        var pinWidth = ImGui.GetFrameHeight() + style.ItemInnerSpacing.X + ImGui.CalcTextSize("Pin").X;
        var linksWidth = kofiButtonWidth + discordButtonWidth + (style.ItemSpacing.X * 2);
        var clusterWidth = pinWidth + (config.ShowHeaderLinks && kofiButtonWidth > 0 ? linksWidth : 0);
        ImGui.SameLine(Math.Max(ImGui.GetCursorPosX(), ImGui.GetContentRegionMax().X - clusterWidth));
        var pinned = Pinned;
        if (ImGui.Checkbox("Pin", ref pinned))
            Pinned = pinned;
        if (config.ShowHeaderLinks)
            DrawLinks();
        if (s.WasResetDueToFantasia)
            ImGui.TextColored(Theme.Amber, "Plate was reset by Fantasia.");

        if (router.CanSwitch && ImGui.SmallButton($"Switch to {router.Stashed!.Snapshot.Name}"))
            router.Switch();

        DrawRecentAndFavorites();
        DrawShareButtons();
        ImGui.Separator();

        if (ImGui.BeginTabBar("PlatePeekTabs"))
        {
            if (ImGui.BeginTabItem("Design"))
            {
                ImGui.BeginChild("body");
                DrawDesignActions();
                DrawOwnershipSummary(view.DesignItems, "design pieces");
                DrawItemTable("design", view.DesignItems);
                ImGui.Spacing();
                ImGui.TextUnformatted($"Invert Portrait Placement: {(s.InvertPortraitPlacement ? "Yes" : "No")}");
                ImGui.EndChild();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Portrait"))
            {
                ImGui.BeginChild("body");
                DrawPortraitActions();
                DrawOwnershipSummary(view.PortraitItems, "portrait pieces");
                DrawItemTable("portrait", view.PortraitItems);
                ImGui.Spacing();
                ImGui.TextUnformatted($"Pose frame: {s.Portrait.AnimationProgress.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}");
                ImGui.TextUnformatted($"Expression: {view.ExpressionName}");
                ImGui.TextUnformatted($"Camera zoom: {s.Portrait.CameraZoom}   Rotation: {s.Portrait.ImageRotation}");
                ImGui.TextUnformatted(
                    $"Directional light: RGB({s.Portrait.DirectionalLightingColorRed}, {s.Portrait.DirectionalLightingColorGreen}, {s.Portrait.DirectionalLightingColorBlue}) " +
                    $"{s.Portrait.DirectionalLightingBrightness}%  V{s.Portrait.DirectionalLightingVerticalAngle}° H{s.Portrait.DirectionalLightingHorizontalAngle}°");
                ImGui.TextUnformatted(
                    $"Ambient light: RGB({s.Portrait.AmbientLightingColorRed}, {s.Portrait.AmbientLightingColorGreen}, {s.Portrait.AmbientLightingColorBlue}) " +
                    $"{s.Portrait.AmbientLightingBrightness}%");
                ImGui.Spacing();
                ImGui.Separator();
                ImGui.TextUnformatted("Gear");
                DrawItemTable("gear", view.GearItems, showCategory: false);
                ImGui.EndChild();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Profile"))
            {
                ImGui.BeginChild("body");
                ImGui.TextUnformatted($"Favored job: {view.PreferredJobName}");
                if (view.GrandCompanyName.Length > 0)
                    ImGui.TextUnformatted($"Grand Company: {view.GrandCompanyName} (rank {s.GcRank})");
                if (s.FreeCompany.Length > 0)
                    ImGui.TextUnformatted($"Free Company: {s.FreeCompany}");
                ImGui.TextWrapped($"Playstyles: {string.Join(", ", view.PlayStyleNames)}");
                DrawActiveHours("Weekdays", s.ActiveHoursWeekdays);
                DrawActiveHours("Weekends", s.ActiveHoursWeekends);
                if (s.SearchComment.Length > 0)
                {
                    ImGui.Separator();
                    ImGui.TextUnformatted("Comment");
                    ImGui.TextWrapped(s.SearchComment);
                    if (ImGui.IsItemHovered())
                    {
                        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                        ImGui.SetTooltip("Click to copy.");
                        if (ImGui.IsItemClicked())
                        {
                            ImGui.SetClipboardText(s.SearchComment);
                            Services.ChatGui.Print("[PlatePeek] Search comment copied.");
                        }
                    }
                }
                ImGui.EndChild();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }
    }

    private void DrawHeader()
    {
        ImGui.TextColored(Theme.Muted, "PLATEPEEK");

        // No title bar, so the header buttons are ours.
        var style = ImGui.GetStyle();
        var cog = FontAwesomeIcon.Cog.ToIconString();
        var times = FontAwesomeIcon.Times.ToIconString();
        ImGui.PushFont(UiBuilder.IconFont);
        var width = ImGui.CalcTextSize(cog).X + ImGui.CalcTextSize(times).X + (style.FramePadding.X * 4) + style.ItemSpacing.X;
        ImGui.PopFont();
        ImGui.SameLine(ImGui.GetContentRegionMax().X - width);
        if (Theme.HeaderButton(cog, "Settings"))
            ShowSettings = !ShowSettings;
        ImGui.SameLine();
        if (Theme.HeaderButton(times, "Hide. /platepeek show brings it back."))
            IsOpen = false;
    }

    private void DrawLinks()
    {
        ImGui.SameLine();
        if (ImGuiComponents.IconButtonWithText(Dalamud.Interface.FontAwesomeIcon.Coffee, "Support",
            new System.Numerics.Vector4(1.0f, 0.35f, 0.35f, 0.9f),
            new System.Numerics.Vector4(1.0f, 0.25f, 0.25f, 1.0f),
            new System.Numerics.Vector4(1.0f, 0.35f, 0.35f, 0.75f)))
        {
            Dalamud.Utility.Util.OpenLink("https://ko-fi.com/valiice");
        }
        kofiButtonWidth = ImGui.GetItemRectSize().X;
        ImGui.SameLine();
        if (Theme.DiscordButton("Discord"))
            Dalamud.Utility.Util.OpenLink(Theme.DiscordLink);
        discordButtonWidth = ImGui.GetItemRectSize().X;
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Join Vali's Plugins on Discord: help, ideas and release news.");
    }

    private void DrawSettings()
    {
        Toggle("Auto-open inspector when viewing a plate", config.AutoOpen, v => config.AutoOpen = v, null);
        using (ImRaii.Disabled(!config.AutoOpen))
        {
            ImGui.Indent();
            Toggle("Don't auto-open for my own plate", config.IgnoreOwnPlate, v => config.IgnoreOwnPlate = v, null);
            Toggle("Open next to the plate window", config.DockToPlate, v => config.DockToPlate = v,
                "Places the inspector beside the plate each time it auto-opens: on the right, or on the left when the right would run off screen.");
            ImGui.Unindent();
        }
        Toggle("Write debug dumps", config.DebugDumps, v => config.DebugDumps = v,
            "Saves each captured plate as JSON in the plugin config folder (dumps/). Newest 20 are kept.");
        Toggle("Show Support and Discord buttons", config.ShowHeaderLinks, v => config.ShowHeaderLinks = v, null);
        ImGui.Dummy(new System.Numerics.Vector2(0, 4 * ImGuiHelpers.GlobalScale));
    }

    private void Toggle(string label, bool value, Action<bool> set, string? tooltip)
    {
        if (ImGui.Checkbox(label, ref value))
        {
            set(value);
            config.Save();
        }

        if (tooltip != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(tooltip);
    }

    private static void RowLabel(string text)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.Muted, text);
        ImGui.SameLine(58 * ImGuiHelpers.GlobalScale);
    }

    private void DrawShareButtons()
    {
        if (view == null)
            return;

        RowLabel("SHARE");
        if (ImGui.Button("Copy look code"))
            OnCopyLook?.Invoke(view);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Copies design, portrait and gear list as one code. Other PlatePeek users paste it to see and import this look.\nGear is for viewing and Try on; it is not equipped.");
        ImGui.SameLine();
        if (ImGui.Button("Copy as text"))
            OnCopyText?.Invoke(view);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Copies the plate as a readable list of its pieces.");
        ImGui.SameLine();
        if (ImGui.Button("Paste code"))
            OnPasteLook?.Invoke();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Loads a look code, design code or Portrait Helper preset from your clipboard into this window.");
    }

    private void DrawDesignActions()
    {
        if (view == null)
            return;

        var designEditorOpen = IsDesignEditorOpen?.Invoke() ?? false;
        using (ImRaii.Disabled(!designEditorOpen))
        {
            if (ImGui.Button("Import into my design editor"))
                OnImportDesign?.Invoke(view);
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(designEditorOpen
                ? "Applies this design to your open editor. Check the preview and hit Save after."
                : "Open your plate design editor first: your plate > Edit Plate > Edit Design.");
        ImGui.Spacing();
    }

    private void DrawPortraitActions()
    {
        if (view == null)
            return;

        var editorOpen = IsBannerEditorOpen?.Invoke() ?? false;
        using (ImRaii.Disabled(!editorOpen))
        {
            if (ImGui.Button("Import into my portrait editor"))
                OnImportPortrait?.Invoke(view);
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(editorOpen
                ? $"Applies {view.Snapshot.Name}'s captured portrait to your open editor."
                : "Open your own portrait editor first:\nyour plate > Edit Plate > Portrait > Edit (plate portrait),\nor Portraits list > Edit (gearset portrait).\nThe import lands in whichever editor you opened; hit Save after.");
        ImGui.SameLine();
        if (ImGui.Button("Copy preset"))
            OnCopyPreset?.Invoke(view);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Copies the portrait as a preset code for Portrait Helper.");
        ImGui.Spacing();
    }

    private void DrawRecentAndFavorites()
    {
        RowLabel("SAVED");
        if (router.History.Count > 1)
        {
            ImGui.SetNextItemWidth(170);
            if (ImGui.BeginCombo("##recent", "Recent plates"))
            {
                foreach (var entry in router.History)
                {
                    if (ImGui.Selectable($"{entry.Snapshot.Name}##{entry.Snapshot.ContentId}", entry == view))
                        router.Show(entry);
                }
                ImGui.EndCombo();
            }
            ImGui.SameLine();
        }

        DrawFavorites();
    }

    private void DrawFavorites()
    {
        if (view != null)
        {
            if (ImGui.Button("Save favorite"))
            {
                favoriteName = view.Snapshot.Name;
                ImGui.OpenPopup("PlatePeekSaveFavorite");
            }
            if (ImGui.BeginPopup("PlatePeekSaveFavorite"))
            {
                ImGui.SetNextItemWidth(220);
                var enter = ImGui.InputText("##favName", ref favoriteName, 64, ImGuiInputTextFlags.EnterReturnsTrue);
                ImGui.SameLine();
                if ((ImGui.Button("Save") || enter) && favoriteName.Trim().Length > 0)
                {
                    OnSaveFavorite?.Invoke(favoriteName.Trim(), view);
                    ImGui.CloseCurrentPopup();
                }
                ImGui.EndPopup();
            }
            ImGui.SameLine();
        }

        var favorites = ListFavorites?.Invoke() ?? [];
        using (ImRaii.Disabled(favorites.Count == 0))
        {
            ImGui.SetNextItemWidth(170);
            if (ImGui.BeginCombo("##favorites", favorites.Count == 0 ? "No favorites yet" : "Favorites"))
            {
                foreach (var name in favorites)
                {
                    if (ImGui.Selectable($"{name}##fav", false, ImGuiSelectableFlags.None, new System.Numerics.Vector2(200, 0)))
                        OnLoadFavorite?.Invoke(name);
                    ImGui.SameLine();
                    if (ImGuiComponents.IconButton($"##del_{name}", FontAwesomeIcon.Trash))
                        OnDeleteFavorite?.Invoke(name);
                    if (ImGui.IsItemHovered())
                        ImGui.SetTooltip("Delete this favorite");
                }
                ImGui.EndCombo();
            }
        }
    }

    private void DrawOwnershipSummary(IReadOnlyList<ResolvedItem> items, string what)
    {
        if (view == null || view.Snapshot.IsSelf)
            return;

        var known = items.Where(i => i.Unlocked != null).ToList();
        if (known.Count == 0)
            return;

        var missing = known.Where(i => i.Unlocked == false).Select(i => i.Name).ToList();
        var unchecked_ = items.Count - known.Count;
        var suffix = unchecked_ > 0 ? $" ({unchecked_} unchecked)" : "";
        if (missing.Count == 0)
            ImGui.TextColored(Theme.Green, $"You own all {known.Count} {what}.{suffix}");
        else
            ImGui.TextWrapped($"You own {known.Count - missing.Count} of {known.Count} {what}{suffix}. Missing: {string.Join(", ", missing)}");
        ImGui.Spacing();
    }

    private void DrawItemTable(string id, IReadOnlyList<ResolvedItem> items, bool showCategory = true)
    {
        if (!ImGui.BeginTable($"###platePeek_{id}", showCategory ? 4 : 3, ImGuiTableFlags.SizingFixedFit))
            return;

        ImGui.TableSetupColumn("icon", ImGuiTableColumnFlags.WidthFixed);
        if (showCategory)
            ImGui.TableSetupColumn("category", ImGuiTableColumnFlags.WidthFixed);
        ImGui.TableSetupColumn("name", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("status", ImGuiTableColumnFlags.WidthFixed);

        foreach (var item in items)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            DrawIcon(item.IconId);

            if (showCategory)
            {
                ImGui.TableNextColumn();
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(item.Category);
            }

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            DrawNameLink(item);

            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            if (showCategory)
            {
                DrawStatusCell(item);
            }
            else if (item.Category == "Item" && OnTryOn != null)
            {
                if (ImGui.SmallButton($"Try on##{item.RowId}"))
                    OnTryOn(item);
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("Preview this piece (with its dyes) in the fitting room.");
            }
        }

        ImGui.EndTable();
    }

    private static void DrawIcon(uint iconId)
    {
        if (iconId == 0)
            return;

        var wrap = Services.TextureProvider.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrEmpty();
        if (wrap.Height == 0)
            return;

        const float height = 24f;
        var width = Math.Min(height * wrap.Width / wrap.Height, 96f);
        ImGui.Image(wrap.Handle, new System.Numerics.Vector2(width, height));

        if (wrap.Width != wrap.Height && ImGui.IsItemHovered())
        {
            var scale = Math.Min(1f, 480f / wrap.Width);
            ImGui.BeginTooltip();
            ImGui.Image(wrap.Handle, new System.Numerics.Vector2(wrap.Width * scale, wrap.Height * scale));
            ImGui.EndTooltip();
        }
    }

    private static void DrawNameLink(ResolvedItem item)
    {
        ImGui.TextUnformatted(item.Name);
        if (item.LinkUrl is not { Length: > 0 } url || !ImGui.IsItemHovered())
            return;

        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        ImGui.SetTooltip("Click to look up in your browser.");
        if (ImGui.IsItemClicked())
            Dalamud.Utility.Util.OpenLink(url);
    }

    private static void DrawStatusCell(ResolvedItem item)
    {
        var (text, color) = item.Unlocked switch
        {
            true => ("owned", Theme.Green),
            false => ("missing", Theme.Red),
            _ => ("?", Theme.Muted),
        };
        Theme.Pill(text, color);

        if (item.Unlocked != true && ImGui.IsItemHovered())
        {
            var lines = new List<string>();
            if (item.Unlocked == null)
                lines.Add("Ownership can't be checked right now.");
            if (item.UnlockHint is { Length: > 0 } hint)
                lines.Add($"Source: {hint}");
            if (lines.Count > 0)
                ImGui.SetTooltip(string.Join("\n", lines));
        }
    }

    private static void DrawActiveHours(string label, uint bitmask)
        => ImGui.TextWrapped($"{label}: {PlateTextSummary.FormatActiveHours(bitmask)}");
}
