using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Lueftungstool.Wpf.Services;

namespace Lueftungstool.Wpf.ViewModels;

/// <summary>
/// App-weiter, freier AI-Assistent für HLK- und Regeltechnik-Fragen.
/// Vormals ein Sub-Tab innerhalb von "Funktion &amp; Regelung"; jetzt global
/// über einen Button im Anwendungs-Header erreichbar (<see cref="Dialogs.AiAssistantDialog"/>).
/// Hält keinen Anlagenbezug — ruft ausschliesslich
/// <see cref="AiDescriptionService.SendFreeformAsync"/>.
/// </summary>
public partial class AiAssistantViewModel : ObservableObject
{
    [ObservableProperty]
    private string aiChatQuestion = string.Empty;

    [ObservableProperty]
    private string aiChatAnswer = string.Empty;

    [ObservableProperty]
    private bool isAiChatGenerating;

    [ObservableProperty]
    private string? aiChatStatusMessage;

    private CancellationTokenSource? _aiChatCts;

    [RelayCommand]
    private async Task SendAiChat()
    {
        if (string.IsNullOrWhiteSpace(AiChatQuestion)) return;

        IsAiChatGenerating = true;
        AiChatStatusMessage = null;
        _aiChatCts = new CancellationTokenSource();

        try
        {
            var result = await AiDescriptionService.SendFreeformAsync(
                AiChatQuestion, _aiChatCts.Token);

            if (result.Success && result.Text != null)
            {
                AiChatAnswer = result.Text;
                AiChatStatusMessage = result.Remaining.HasValue
                    ? $"Antwort erhalten ({result.Remaining} Anfragen verbleibend heute)"
                    : "Antwort erhalten";
            }
            else
            {
                AiChatStatusMessage = result.ErrorMessage ?? "Unbekannter Fehler";
            }
        }
        catch (OperationCanceledException)
        {
            AiChatStatusMessage = "Abgebrochen";
        }
        finally
        {
            IsAiChatGenerating = false;
            _aiChatCts?.Dispose();
            _aiChatCts = null;
        }
    }

    [RelayCommand]
    private void CancelAiChat()
    {
        _aiChatCts?.Cancel();
    }

    [RelayCommand]
    private void CopyAiChatAnswer()
    {
        if (string.IsNullOrWhiteSpace(AiChatAnswer)) return;
        try { System.Windows.Clipboard.SetText(AiChatAnswer); }
        catch (Exception ex)
        {
            // CLIPBRD_E_CANT_OPEN: Zwischenablage kann von anderem Prozess belegt sein.
            Serilog.Log.Warning(ex, "KI-Antwort konnte nicht in die Zwischenablage kopiert werden");
        }
    }
}
