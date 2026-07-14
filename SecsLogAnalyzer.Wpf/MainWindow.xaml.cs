using System.Windows;
using SecsLogAnalyzer.Wpf.ViewModels;

namespace SecsLogAnalyzer.Wpf;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }
}