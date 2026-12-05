using SkyBadge.Controls;
using SkyBadge.ViewModels;

namespace SkyBadge.Pages;

public partial class StatusPage : SmoothScrollPage
{
    public StatusPage()
    {
        InitializeComponent();
        DataContext = new StatusPageViewModel();
    }
}
