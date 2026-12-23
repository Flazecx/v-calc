using IxMilia.Dxf;
using IxMilia.Dxf.Entities;
using Lueftungstool.Wpf.ViewModels;
using System.IO;

namespace Lueftungstool.Tests;

/// <summary>
/// Persistenz der Grundriss-Hinterlegung im Schema-Canvas (SchemaDto.FloorPlan*):
/// Pfad + Darstellungsparameter überleben den Round-Trip, die Geometrie wird beim
/// Laden aus der DXF re-importiert. Vor diesem Fix wurden die Felder gar nicht
/// gemappt — ein hinterlegter Grundriss ging beim Speichern/Laden verloren.
/// </summary>
public class SchemaFloorPlanPersistenceTests : IDisposable
{
    private readonly string _tempDir;

    public SchemaFloorPlanPersistenceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "vcalc-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { /* best effort */ }
    }

    private string WriteMinimalDxf()
    {
        var dxf = new DxfFile();
        dxf.Entities.Add(new DxfLine(new DxfPoint(0, 0, 0), new DxfPoint(1000, 0, 0)));
        dxf.Entities.Add(new DxfLine(new DxfPoint(1000, 0, 0), new DxfPoint(1000, 500, 0)));
        var path = Path.Combine(_tempDir, "grundriss.dxf");
        using var fs = File.Create(path);
        dxf.Save(fs);
        return path;
    }

    [Fact]
    public void ToSchemaDto_PersistsFloorPlanFields()
    {
        var vm = new SchemaViewModel
        {
            FloorPlanFilePath = @"C:\plaene\eg.dxf",
            FloorPlanScalePixelsPerMm = 0.42,
            FloorPlanOffsetX = 12.5,
            FloorPlanOffsetY = -7.25,
            FloorPlanOpacity = 0.55,
            FloorPlanVisible = true,
        };

        var dto = vm.ToSchemaDto();

        Assert.Equal(@"C:\plaene\eg.dxf", dto.FloorPlanDxfPath);
        Assert.Equal(0.42, dto.FloorPlanScale, 6);
        Assert.Equal(12.5, dto.FloorPlanOffsetX, 6);
        Assert.Equal(-7.25, dto.FloorPlanOffsetY, 6);
        Assert.Equal(0.55, dto.FloorPlanOpacity, 6);
        Assert.True(dto.FloorPlanVisible);
    }

    [Fact]
    public void RoundTrip_ReimportsFloorPlanGeometryFromDxf()
    {
        var dxfPath = WriteMinimalDxf();

        var vm1 = new SchemaViewModel();
        vm1.RestoreFloorPlan(dxfPath, 0.5, 10, 20, 0.4, visible: true);
        Assert.NotNull(vm1.FloorPlan);
        Assert.Equal(2, vm1.FloorPlanLines.Count);

        var dto = vm1.ToSchemaDto();
        var vm2 = new SchemaViewModel();
        vm2.ApplySchemaDto(dto);

        Assert.Equal(dxfPath, vm2.FloorPlanFilePath);
        Assert.NotNull(vm2.FloorPlan);
        Assert.Equal(2, vm2.FloorPlanLines.Count);
        Assert.Equal(0.5, vm2.FloorPlanScalePixelsPerMm, 6);
        Assert.Equal(10, vm2.FloorPlanOffsetX, 6);
        Assert.Equal(20, vm2.FloorPlanOffsetY, 6);
        Assert.Equal(0.4, vm2.FloorPlanOpacity, 6);
        Assert.True(vm2.FloorPlanVisible);
    }

    [Fact]
    public void MissingDxfFile_KeepsPathAndSettings_WithoutThrowing()
    {
        var dto = new SchemaViewModel().ToSchemaDto();
        dto.FloorPlanDxfPath = Path.Combine(_tempDir, "geloescht.dxf"); // existiert nicht
        dto.FloorPlanScale = 0.7;
        dto.FloorPlanOffsetX = 5;
        dto.FloorPlanOffsetY = 6;
        dto.FloorPlanOpacity = 0.2;
        dto.FloorPlanVisible = true;

        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(dto); // darf nicht werfen

        Assert.Null(vm.FloorPlan);
        Assert.Equal(dto.FloorPlanDxfPath, vm.FloorPlanFilePath);
        Assert.Equal(0.7, vm.FloorPlanScalePixelsPerMm, 6);

        // Kein stiller Datenverlust: erneutes Speichern trägt den Pfad weiter.
        var dto2 = vm.ToSchemaDto();
        Assert.Equal(dto.FloorPlanDxfPath, dto2.FloorPlanDxfPath);
        Assert.Equal(0.2, dto2.FloorPlanOpacity, 6);
    }

    [Fact]
    public void OldProject_WithoutFloorPlan_LoadsClean()
    {
        var dto = new SchemaViewModel().ToSchemaDto();
        dto.FloorPlanDxfPath = null;

        var vm = new SchemaViewModel();
        vm.ApplySchemaDto(dto);

        Assert.Null(vm.FloorPlan);
        Assert.Null(vm.FloorPlanFilePath);
        Assert.False(vm.FloorPlanVisible);
        Assert.Empty(vm.FloorPlanLines);
    }

    [Fact]
    public void RemoveFloorPlan_ThenRoundTrip_StaysRemoved()
    {
        var dxfPath = WriteMinimalDxf();
        var vm = new SchemaViewModel();
        vm.RestoreFloorPlan(dxfPath, 0.5, 0, 0, 0.3, visible: true);
        vm.RemoveFloorPlanCommand.Execute(null);

        var dto = vm.ToSchemaDto();
        Assert.Null(dto.FloorPlanDxfPath);

        var vm2 = new SchemaViewModel();
        vm2.ApplySchemaDto(dto);
        Assert.Null(vm2.FloorPlan);
        Assert.False(vm2.FloorPlanVisible);
    }
}
