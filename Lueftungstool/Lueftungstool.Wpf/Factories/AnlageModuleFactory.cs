using Lueftungstool.Wpf.ViewModels;

namespace Lueftungstool.Wpf.Factories;

/// <summary>
/// Creates per-Anlage document module ViewModels.
/// <para>
/// Stateless services (e.g. project-level identification via <see cref="AnlagenInfoViewModel"/>)
/// are shared across all calls; stateful ViewModels are always created fresh per Anlage so that
/// every ventilation system owns an independent copy of its document data.
/// </para>
/// </summary>
public sealed class AnlageModuleFactory
{
    private readonly AnlagenInfoViewModel _projectInfo;
    private readonly Services.AppNotificationService? _notifications;

    /// <summary>
    /// Initialises the factory with the project-wide identification data that every
    /// per-Anlage document module needs as a read-only reference.
    /// </summary>
    /// <param name="projectInfo">
    /// The project-level info ViewModel (<c>ProjektName</c>, <c>Standort</c>, …).
    /// This instance is shared (not cloned) because it carries no per-Anlage state.
    /// </param>
    /// <param name="notifications">
    /// Globaler Notification-Service; wird an die erzeugten Module weitergereicht.
    /// </param>
    public AnlageModuleFactory(AnlagenInfoViewModel projectInfo, Services.AppNotificationService? notifications = null)
    {
        _projectInfo = projectInfo;
        _notifications = notifications;
    }

    /// <summary>
    /// Creates a fresh, independent set of per-Anlage document module ViewModels.
    /// Call this once per Anlage; do <em>not</em> reuse the returned instances across Anlagen.
    /// </summary>
    /// <returns>
    /// A named tuple containing:
    /// <list type="bullet">
    ///   <item><see cref="FunctionalDescriptionViewModel"/> – Funktionsbeschrieb</item>
    ///   <item><see cref="MaintenanceDocumentViewModel"/> – Wartungsdokument</item>
    ///   <item><see cref="InbetriebnahmeViewModel"/> – Inbetriebnahme / Messprotokoll</item>
    /// </list>
    /// </returns>
    public (FunctionalDescriptionViewModel FunctionalDescription,
            MaintenanceDocumentViewModel MaintenanceDocument,
            InbetriebnahmeViewModel Inbetriebnahme) CreateModules()
    {
        var functionalDescription = new FunctionalDescriptionViewModel
        {
            ProjectInfo = _projectInfo
        };

        var maintenanceDocument = new MaintenanceDocumentViewModel(_notifications)
        {
            ProjectInfo = _projectInfo
        };

        var inbetriebnahme = new InbetriebnahmeViewModel
        {
            ProjectInfo = _projectInfo
        };

        return (functionalDescription, maintenanceDocument, inbetriebnahme);
    }
}
