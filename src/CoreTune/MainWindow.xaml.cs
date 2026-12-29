using System.Windows;
using System.Windows.Input;
using CoreTune.Core;
using Microsoft.Win32;

namespace CoreTune;

public partial class MainWindow : Window
{
    readonly MainViewModel _vm = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        _vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(MainViewModel.Page)) Scroll.ScrollToTop(); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
            else if (e.Key == Key.Escape && SearchBox.IsKeyboardFocused) { SearchBox.Clear(); e.Handled = true; }
        };
        Loaded += async (_, _) => await _vm.Open();
    }

    async void RunAction(object sender, RoutedEventArgs e) => await _vm.Act();
    async void RunSecond(object sender, RoutedEventArgs e) => await _vm.ActSecond();
    async void SelectRecommended(object sender, RoutedEventArgs e) => await _vm.Select(Preset.Recommended);
    async void SelectMax(object sender, RoutedEventArgs e) => await _vm.Select(Preset.Max);

    const string SetupFiles = "CoreTune setup|*.coretune";

    async void SaveSetup(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = SetupFiles, FileName = "My setup.coretune" };
        if (dialog.ShowDialog(this) == true) await _vm.SaveSetup(dialog.FileName);
    }

    async void LoadSetup(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = SetupFiles };
        if (dialog.ShowDialog(this) == true) await _vm.LoadSetup(dialog.FileName);
    }
    async void RestorePoint(object sender, RoutedEventArgs e) => await _vm.CreateRestorePoint();
    async void RestartExplorer(object sender, RoutedEventArgs e) => await _vm.RestartExplorer();
    async void UndoAll(object sender, RoutedEventArgs e) => await _vm.UndoAll();
}
