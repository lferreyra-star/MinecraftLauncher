using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using XdLauncher.Core;
using XdLauncher.Services;
using XdLauncher.ViewModels;

namespace XdLauncher;

public partial class MainWindow : Window
{
    private readonly ShellViewModel _viewModel;
    private bool _initialSizeApplied;
    private double _appliedScale = 1.0;
    private object? _currentPage;

    public MainWindow(ShellViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        _viewModel.CommandPaletteRequested += () =>
            new Views.Dialogs.CommandPaletteWindow(_viewModel) { Owner = this }.ShowDialog();
        _currentPage = viewModel.CurrentPage;
        PageHost.Content = _currentPage;

        var settings = viewModel.Settings.Settings;
        Width = Math.Max(MinWidth, settings.WindowWidth);
        Height = Math.Max(MinHeight, settings.WindowHeight);
        if (settings.WindowMaximized)
            WindowState = WindowState.Maximized;

        ApplyScale(initial: true);

        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        StateChanged += (_, _) => UpdateMaximizeGlyph();
        viewModel.Settings.WindowPlacementChanged += ApplyWindowPlacement;
        viewModel.Settings.ScaleChanged += () => ApplyScale(initial: false);
        viewModel.PropertyChanged += ViewModelOnPropertyChanged;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _initialSizeApplied = true;
        ClampToWorkArea();
        UpdateMaximizeGlyph();
        PageHost.Opacity = 1;
    }

    private void ViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.CurrentPage))
            TransitionToPage(_viewModel.CurrentPage);
    }

    private void TransitionToPage(object newPage)
    {
        if (PageHost is null || ReferenceEquals(newPage, _currentPage))
            return;

        PageHost.Content = newPage;
        PageHost.Opacity = 1;
        _currentPage = newPage;
        AnimatePage();
    }

    internal void RunVisualSmokeTest()
        => AnimatePage();

    private void AnimatePage(bool initial = false)
    {
        if (PageHost is null)
            return;
        var direction = _viewModel.NavigationDirection >= 0 ? 1 : -1;
        AnimationHelper.AnimateTransitionEnter(PageHost, direction, initial);
    }

    private void ApplyScale(bool initial)
    {
        var scale = Math.Clamp(_viewModel.Settings.UiScale, 0.85, 1.15);
        if (!initial && Math.Abs(scale - _appliedScale) > 0.001)
        {
            Width = Math.Max(MinWidth, Width * scale / _appliedScale);
            Height = Math.Max(MinHeight, Height * scale / _appliedScale);
        }

        _appliedScale = scale;
        RootLayout.LayoutTransform = new System.Windows.Media.ScaleTransform(scale, scale);
        if (!initial)
            ClampToWorkArea();
    }

    private void ClampToWorkArea()
    {
        if (!_initialSizeApplied || WindowState == WindowState.Maximized)
            return;

        var work = SystemParameters.WorkArea;
        var maxWidth = Math.Max(MinWidth, work.Width - 24);
        var maxHeight = Math.Max(MinHeight, work.Height - 24);
        if (Width > maxWidth)
            Width = maxWidth;
        if (Height > maxHeight)
            Height = maxHeight;

        if (Left + Width > work.Right)
            Left = work.Right - Width;
        if (Top + Height > work.Bottom)
            Top = work.Bottom - Height;
        if (Left < work.Left)
            Left = work.Left;
        if (Top < work.Top)
            Top = work.Top;
    }

    private void ApplyWindowPlacement()
    {
        var settings = _viewModel.Settings.Settings;
        if (WindowState == WindowState.Maximized)
            WindowState = WindowState.Normal;

        Width = Math.Max(MinWidth, settings.WindowWidth);
        Height = Math.Max(MinHeight, settings.WindowHeight);
        ClampToWorkArea();
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        var settings = _viewModel.Settings.Settings;
        settings.WindowMaximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal)
        {
            settings.WindowWidth = (int)Math.Round(Width);
            settings.WindowHeight = (int)Math.Round(Height);
        }
        _viewModel.Settings.Save();
        _viewModel.Shutdown();
    }

    private void UpdateMaximizeGlyph()
    {
        if (MaximizeButton is not null)
            MaximizeButton.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e)
        => Close();

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (FindAncestor<Button>(e.OriginalSource as DependencyObject) is not null ||
            FindAncestor<TextBox>(e.OriginalSource as DependencyObject) is not null)
            return;

        if (e.ClickCount == 2)
        {
            Maximize_Click(sender, e);
            return;
        }

        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try
            {
                DragMove();
            }
            catch
            {
            }
        }
    }

    private void GlobalSearch_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        var query = GlobalSearchBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            _viewModel.OpenCommandPaletteCommand.Execute(null);
            return;
        }

        var section = _viewModel.Navigation.FirstOrDefault(item =>
            item.Key.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Subtitle.Contains(query, StringComparison.OrdinalIgnoreCase));
        if (section is not null)
        {
            _viewModel.NavigateCommand.Execute(section.Key);
            GlobalSearchBox.Text = string.Empty;
            return;
        }

        if (_viewModel.Java.Versions.Any(version => version.Id.Contains(query, StringComparison.OrdinalIgnoreCase)))
        {
            _viewModel.NavigateCommand.Execute("java");
            GlobalSearchBox.Text = string.Empty;
            return;
        }

        ToastHub.Info($"Sin resultados para «{query}».");
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        GlobalSearchBox.Text = string.Empty;
        GlobalSearchBox.Focus();
    }

    private void Notifications_Click(object sender, RoutedEventArgs e)
        => NotificationsPopup.IsOpen = !NotificationsPopup.IsOpen;

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match)
                return match;
            current = System.Windows.Media.VisualTreeHelper.GetParent(current);
        }
        return null;
    }
}
