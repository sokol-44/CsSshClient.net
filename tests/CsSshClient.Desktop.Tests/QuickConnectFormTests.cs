using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CsSshClient.Core.Models;
using CsSshClient.Desktop.ViewModels;
using CsSshClient.Desktop.Views;

namespace CsSshClient.Desktop.Tests;

/// <summary>
/// 0.1.39: headless regression coverage for the Quick Connect form. These tests
/// load the real <see cref="QuickConnectView"/> (XAML + bindings) because the
/// reported defects only reproduce through the control layer: missing startup
/// defaults, a combo that does not fill its column, and a null round-trip from
/// <see cref="NumericUpDown"/> into a non-nullable ViewModel property.
/// </summary>
public sealed class QuickConnectFormTests
{
    /// <summary>Drains posted dispatcher work (bindings and layout are dispatcher-driven).</summary>
    private static void RunDispatcher() => Dispatcher.UIThread.RunJobs();

    /// <summary>Loads the real view in a headless window at the design size.</summary>
    private static (Window Window, QuickConnectView View) Show(QuickConnectViewModel vm)
    {
        var view = new QuickConnectView { DataContext = vm };
        var window = new Window { Content = view, Width = 675, Height = 640 };
        window.Show();
        RunDispatcher();
        window.Measure(new Size(675, 640));
        window.Arrange(new Rect(0, 0, 675, 640));
        RunDispatcher();
        return (window, view);
    }

    /// <summary>Numeric fields in visual-tree order: 0 = Port, 1 = Font size.</summary>
    private static NumericUpDown[] Numerics(QuickConnectView view)
        => [.. view.GetVisualDescendants().OfType<NumericUpDown>()];

    /// <summary>The font combo box (the only ComboBox on the form).</summary>
    private static ComboBox FontCombo(QuickConnectView view)
        => view.GetVisualDescendants().OfType<ComboBox>().Single();

    /// <summary>Startup shows real values (22 / 14 / Universal) and no error text.</summary>
    [AvaloniaFact]
    public void Startup_ShowsDefaults()
    {
        var original = CsSshClient.Desktop.Services.TerminalFontService.SystemFontsProvider;
        CsSshClient.Desktop.Services.TerminalFontService.SystemFontsProvider = () => ["Consolas"];
        try
        {
            var vm = new QuickConnectViewModel(new FakeStorage());
            var (window, view) = Show(vm);

            var numerics = Numerics(view);
            Assert.Equal(2, numerics.Length);
            Assert.Equal(22m, numerics[0].Value);
            Assert.Equal(14m, numerics[1].Value);
            // What the user actually sees: the text box must render the value, not blank.
            Assert.Equal("22", numerics[0].Text);
            Assert.Equal("14", numerics[1].Text);
            var combo = FontCombo(view);
            Assert.Equal("Universal (based on DejaVu/Noto)", combo.SelectedItem);
            Assert.Equal("Universal (based on DejaVu/Noto)", combo.SelectionBoxItem);
            Assert.Null(vm.ErrorMessage);

            // No eager validation: editing fields (even invalid ones) never surfaces an error.
            vm.Host = string.Empty;
            vm.Port = 0;
            RunDispatcher();
            Assert.Null(vm.ErrorMessage);

            window.Close();
        }
        finally
        {
            CsSshClient.Desktop.Services.TerminalFontService.SystemFontsProvider = original;
        }
    }

    /// <summary>The combo stretches across the font-family column; no fixed width, no placeholder hack.</summary>
    [AvaloniaFact]
    public void FontCombo_FillsStarColumn()
    {
        var vm = new QuickConnectViewModel(new FakeStorage());
        var (window, view) = Show(vm);

        var combo = FontCombo(view);
        var host = Assert.IsType<StackPanel>(combo.Parent);
        var grid = Assert.IsType<Grid>(host.Parent);
        var columnWidth = grid.ColumnDefinitions[0].ActualWidth;

        Assert.Equal(HorizontalAlignment.Stretch, combo.HorizontalAlignment);
        Assert.True(double.IsNaN(combo.Width), "combo must not pin a fixed Width");
        Assert.True(string.IsNullOrEmpty(combo.PlaceholderText), "placeholder must not stand in for a value");
        Assert.True(columnWidth > 100, $"star column measured {columnWidth}");
        var expected = columnWidth - host.Margin.Left - host.Margin.Right;
        Assert.True(
            combo.Bounds.Width >= expected - 1,
            $"combo width {combo.Bounds.Width} does not fill column {columnWidth} (minus margins {expected})");

        window.Close();
    }

    /// <summary>Clearing a numeric field leaves the VM null, raises no binding error, and is reported only on Connect.</summary>
    [AvaloniaFact]
    public async Task ClearedNumerics_StayNull_UntilConnect()
    {
        var storage = new FakeStorage();
        var vm = new QuickConnectViewModel(storage);
        var (window, view) = Show(vm);
        var numerics = Numerics(view);

        numerics[0].Text = string.Empty;
        numerics[1].Text = string.Empty;
        numerics[0].Value = null;
        numerics[1].Value = null;
        RunDispatcher();

        Assert.Null(vm.Port);
        Assert.Null(vm.FontSize);
        Assert.False(DataValidationErrors.GetHasErrors(numerics[0]));
        Assert.False(DataValidationErrors.GetHasErrors(numerics[1]));
        Assert.Null(vm.ErrorMessage);

        vm.Host = "rig";
        vm.Username = "u";
        await vm.ConnectCommand.ExecuteAsync(null);

        Assert.NotNull(vm.ErrorMessage);
        Assert.Contains("Port", vm.ErrorMessage);

        // Font size is validated independently (still null here).
        vm.Port = 22;
        await vm.ConnectCommand.ExecuteAsync(null);
        Assert.Contains("Font size", vm.ErrorMessage);

        // Save reuses the same validation and never persists a null-derived value.
        await vm.SaveProfileCommand.ExecuteAsync(null);
        Assert.Contains("Font size", vm.ErrorMessage);
        Assert.Empty(storage.Profiles);

        window.Close();
    }

    /// <summary>A sparse saved profile backfills form defaults without rewriting storage.</summary>
    [AvaloniaFact]
    public void SelectedProfile_BackfillsMissingValues()
    {
        var original = CsSshClient.Desktop.Services.TerminalFontService.SystemFontsProvider;
        CsSshClient.Desktop.Services.TerminalFontService.SystemFontsProvider = () => ["Consolas"];
        try
        {
            var storage = new FakeStorage();
            var sparse = new SessionProfile
            {
                Name = "sparse",
                Host = "rig",
                Username = "u",
                Port = 0,
                FontSize = 0,
                FontFamily = "Courier New",
                Compression = string.Empty
            };
            storage.Profiles.Add(sparse);

            var vm = new QuickConnectViewModel(storage);
            var (window, view) = Show(vm);

            vm.SelectedProfile = sparse;
            RunDispatcher();

            var numerics = Numerics(view);
            Assert.Equal(22, vm.Port);
            Assert.Equal(14.0, vm.FontSize);
            // 0.2.16: missing legacy font is preserved (no silent remap) and marked missing.
            Assert.Equal("Courier New", vm.FontFamily);
            Assert.Equal("⚠", vm.FontStatusGlyph);
            Assert.Equal("zlib@openssh.com", vm.Compression);
            Assert.Equal(22m, numerics[0].Value);
            Assert.Equal(14m, numerics[1].Value);
            Assert.Equal("Courier New", FontCombo(view).SelectedItem);
            Assert.Same(sparse, storage.Profiles.Single()); // untouched persisted record

            window.Close();
        }
        finally
        {
            CsSshClient.Desktop.Services.TerminalFontService.SystemFontsProvider = original;
        }
    }
}
