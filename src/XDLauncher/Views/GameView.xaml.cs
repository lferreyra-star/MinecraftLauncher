using System.Windows.Controls;
using XdLauncher.ViewModels;

namespace XdLauncher.Views;

public partial class GameView : UserControl
{
    public GameView()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (DataContext is GameState state)
                await state.RefreshWorldsAsync();
        };
    }
}
