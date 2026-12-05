using System.Collections.Specialized;
using System.Windows.Controls;
using SkyBadge.ViewModels;

namespace SkyBadge.Pages;

public partial class LogPage : Page
{
    private readonly LogPageViewModel _viewModel;

    public LogPage()
    {
        InitializeComponent();
        _viewModel = new LogPageViewModel();
        DataContext = _viewModel;
        _viewModel.ScrollRequested += (_, _) => ScrollToEnd();
        _viewModel.Entries.CollectionChanged += OnEntriesChanged;
        Loaded += (_, _) => ScrollToEnd();
    }

    private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_viewModel.AutoScroll) ScrollToEnd();
    }

    private void ScrollToEnd()
    {
        if (_viewModel.Entries.Count == 0) return;
        LogList.ScrollIntoView(_viewModel.Entries[^1]);
    }
}
