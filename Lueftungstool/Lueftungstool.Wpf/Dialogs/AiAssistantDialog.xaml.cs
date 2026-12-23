using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Dialogs;

/// <summary>
/// App-weiter AI-Assistent (freie HLK-Fragen), geöffnet über den
/// Header-Button im <see cref="MainWindow"/>. Eigene
/// <see cref="AiAssistantViewModel"/>-Instanz, ohne Anlagenbezug.
/// </summary>
public partial class AiAssistantDialog : DialogBase
{
    public AiAssistantDialog()
    {
        InitializeComponent();
        DataContext = new AiAssistantViewModel();
    }
}
