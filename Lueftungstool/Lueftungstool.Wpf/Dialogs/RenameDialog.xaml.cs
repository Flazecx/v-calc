using System.Windows;
using Lueftungstool.Wpf.Dialogs;

namespace Lueftungstool.Wpf.Views;

public partial class RenameDialog : DialogBase
{
    public string NewName { get; set; } = "";

    public RenameDialog()
    {
        InitializeComponent();
        DataContext = this;

        Loaded += (_, __) =>
        {
            InputBox.Focus();
            InputBox.SelectAll();
        };
    }

    public RenameDialog(string currentName) : this()
    {
        NewName = currentName ?? "";
    }

    public RenameDialog(string title, string initialName) : this(initialName)
    {
        Title = title;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
