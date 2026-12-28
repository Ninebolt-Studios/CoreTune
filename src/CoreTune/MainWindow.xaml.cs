using System.Windows;
using CoreTune.Core;

namespace CoreTune;

public partial class MainWindow : Window
{
    readonly MainViewModel _vm = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        _vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(MainViewModel.Page)) Scroll.ScrollToTop(); };
        Loaded += async (_, _) => await _vm.Open();
    }

    async void RunAction(object sender, RoutedEventArgs e) => await _vm.Act();
    void SelectRecommended(object sender, RoutedEventArgs e) => _vm.Select(Preset.Recommended);
    void SelectMax(object sender, RoutedEventArgs e) => _vm.Select(Preset.Max);
    async void RestorePoint(object sender, RoutedEventArgs e) => await _vm.CreateRestorePoint();
    async void RestartExplorer(object sender, RoutedEventArgs e) => await _vm.RestartExplorer();
    async void UndoAll(object sender, RoutedEventArgs e) => await _vm.UndoAll();
}
