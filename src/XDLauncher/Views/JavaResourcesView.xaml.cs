using XdLauncher.ViewModels;

namespace XdLauncher.Views;

public sealed partial class JavaResourcesView : System.Windows.Controls.UserControl
{
    public JavaResourcesView()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (DataContext is JavaResourcesViewModel viewModel)
                await viewModel.InitializeAsync();
        };
    }
}
