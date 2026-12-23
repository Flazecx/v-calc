using CommunityToolkit.Mvvm.ComponentModel;
using Lueftungstool.Wpf.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Wpf.ViewModels;

public partial class SchemaViewModel
{
    // ------------------------------------------------------------
    // Anlagenart: Zu-/Abluft (bidirektional) vs. nur Zuluft / nur Abluft (unidirektional)
    // ------------------------------------------------------------

    /// <summary>Art der Anlage — steuert Geometrie, Track-Darstellung, WRG- und Button-Verfügbarkeit.</summary>
    [ObservableProperty] private AnlagenArt anlagenArt = AnlagenArt.ZuUndAbluft;

    /// <summary>True für unidirektionale Anlagen (nur Zuluft oder nur Abluft).</summary>
    public bool IsUnidirectional => AnlagenArt != AnlagenArt.ZuUndAbluft;

    /// <summary>Die Anlage hat einen Zuluftweg (Aussenluft → Zuluft); fehlt bei «nur Abluft».</summary>
    public bool HasSupplyAir => AnlagenArt != AnlagenArt.NurAbluft;

    /// <summary>Die Anlage hat einen Abluftweg (Abluft → Fortluft); fehlt bei «nur Zuluft».</summary>
    public bool HasExhaustAir => AnlagenArt != AnlagenArt.NurZuluft;

    /// <summary>
    /// Gibt es dieses Medium in der Anlage? Rechnung, Druckverlust, Schall und Bericht
    /// führen nur die vorhandenen Luftwege.
    /// </summary>
    public bool HasMedium(Medium medium)
        => medium is Medium.Aussenluft or Medium.Zuluft ? HasSupplyAir : HasExhaustAir;

    /// <summary>WRG ist nur bei Zu-/Abluft-Anlagen sinnvoll.</summary>
    public bool WrgAvailable => AnlagenArt == AnlagenArt.ZuUndAbluft;

    // Welche Medien (und damit „Gerät hinzufügen"/Raumanschluss-Buttons) sind erlaubt?
    public bool AllowAul => AnlagenArt is AnlagenArt.ZuUndAbluft or AnlagenArt.NurZuluft;
    public bool AllowZul => AnlagenArt is AnlagenArt.ZuUndAbluft or AnlagenArt.NurZuluft;
    public bool AllowAbl => AnlagenArt is AnlagenArt.ZuUndAbluft or AnlagenArt.NurAbluft;
    public bool AllowFol => AnlagenArt is AnlagenArt.ZuUndAbluft or AnlagenArt.NurAbluft;

    /// <summary>Durchgehende Basis-Linien (Y=50/150) zeigen, wenn Zu-/Abluft ohne WRG.</summary>
    public bool ShowBalancedTracksNoWrg => AnlagenArt == AnlagenArt.ZuUndAbluft && !WrgEnabled;

    /// <summary>Geteilte WRG-Track-Segmente zeigen, wenn Zu-/Abluft mit WRG.</summary>
    public bool ShowBalancedTracksWrg => AnlagenArt == AnlagenArt.ZuUndAbluft && WrgEnabled;

    /// <summary>Auswahl-Einträge für die Anlagenart-ComboBox in der Toolbar.</summary>
    public IReadOnlyList<AnlagenArtChoice> AnlagenArtChoices { get; } = new[]
    {
        new AnlagenArtChoice(AnlagenArt.ZuUndAbluft, "Zu-/Abluft"),
        new AnlagenArtChoice(AnlagenArt.NurZuluft,   "nur Zuluft"),
        new AnlagenArtChoice(AnlagenArt.NurAbluft,   "nur Abluft"),
    };

    partial void OnAnlagenArtChanged(AnlagenArt value)
    {
        // Ein zurückgeholter Apparat könnte in einem Luftweg liegen, den es nicht mehr gibt.
        _historyService?.Clear();

        // WRG ist bei unidirektionalen Anlagen nicht sinnvoll → zwangsweise aus.
        // (Löst über OnWrgEnabledChanged einen eigenen Snap/Recalc aus.)
        if (value != AnlagenArt.ZuUndAbluft && WrgEnabled)
            WrgEnabled = false;

        OnPropertyChanged(nameof(IsUnidirectional));
        OnPropertyChanged(nameof(WrgAvailable));
        OnPropertyChanged(nameof(HasSupplyAir));
        OnPropertyChanged(nameof(HasExhaustAir));
        OnPropertyChanged(nameof(AllowAul));
        OnPropertyChanged(nameof(AllowZul));
        OnPropertyChanged(nameof(AllowAbl));
        OnPropertyChanged(nameof(AllowFol));
        OnPropertyChanged(nameof(ShowBalancedTracksNoWrg));
        OnPropertyChanged(nameof(ShowBalancedTracksWrg));

        // Druckverlust, Druckverlauf und Schall führen nur die vorhandenen Luftwege
        ApplyAirSides();

        // Geometrie hat sich geändert → Geräte/Raumanschlüsse/IO-Punkte neu auf die Spuren setzen.
        RequestSnap();
        RebuildAllIoPointPositions();
        RequestRecalc();

        DevicesView?.Refresh();
        DevicesCanvasView?.Refresh();
    }

    /// <summary>
    /// Gibt die vorhandenen Luftwege an Druckverlust-Tab, Druckverlauf und Schall weiter.
    /// Eine reine Abluftanlage hat keine Zuluftseite: deren Tabelle, Summe, Verlauf und
    /// Schallstränge entfallen (gespeicherte Eingaben bleiben erhalten).
    /// </summary>
    private void ApplyAirSides()
    {
        DuctLoss.SetAirSides(HasSupplyAir, HasExhaustAir, WrgEnabled);

        if (!HasSupplyAir)
            SelectedPressureProfileName = PressureProfileChoices[1];
        else if (!HasExhaustAir)
            SelectedPressureProfileName = PressureProfileChoices[0];

        RefreshSoundMedia();
    }

    /// <summary>
    /// Prüft, ob auf die Ziel-Anlagenart umgeschaltet werden darf. Blockiert, solange noch Geräte
    /// oder Raumanschlüsse auf den wegfallenden Medien-Pfaden existieren (kein Datenverlust).
    /// </summary>
    public bool CanSwitchTo(AnlagenArt target, out string? reason)
    {
        reason = null;

        Medium[] dropped = target switch
        {
            AnlagenArt.NurZuluft => new[] { Medium.Abluft, Medium.Fortluft },
            AnlagenArt.NurAbluft => new[] { Medium.Aussenluft, Medium.Zuluft },
            _                    => Array.Empty<Medium>(),
        };
        if (dropped.Length == 0) return true;

        var droppedSet = dropped.ToHashSet();
        bool hasDevices   = Devices.Any(d => droppedSet.Contains(d.Medium));
        bool hasRoomLinks = RoomLinks.Any(r => droppedSet.Contains(r.Medium));

        if (hasDevices || hasRoomLinks)
        {
            var mediaText = target == AnlagenArt.NurZuluft ? "Abluft/Fortluft" : "Aussenluft/Zuluft";
            reason = $"Es existieren noch Geräte oder Raumanschlüsse auf dem {mediaText}-Pfad.\n\n"
                   + "Bitte zuerst entfernen, bevor auf diese Anlagenart umgeschaltet wird.";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Setzt die Anlagenart, sofern erlaubt (siehe <see cref="CanSwitchTo"/>). Gibt false zurück,
    /// wenn der Wechsel blockiert ist.
    /// </summary>
    public bool ApplyAnlagenArt(AnlagenArt target)
    {
        if (target == AnlagenArt) return true;
        if (!CanSwitchTo(target, out _)) return false;

        AnlagenArt = target;
        return true;
    }
}

/// <summary>Eintrag für die Anlagenart-ComboBox.</summary>
public sealed record AnlagenArtChoice(AnlagenArt Art, string Label);
