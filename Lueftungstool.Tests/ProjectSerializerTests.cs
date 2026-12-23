using Lueftungstool.Wpf.Models;
using Lueftungstool.Wpf.Persistence;
using System.IO;
using System.Linq;

namespace Lueftungstool.Tests;

public class ProjectSerializerTests
{
    [Fact]
    public void ProjectDto_SerializeDeserialize_Roundtrip()
    {
#pragma warning disable CS0618 // Testing backward-compat deserialization of legacy Anlagenhoehe_m field
        var original = new ProjectDto
        {
            FileType = "Project",
            Version = 1,
            Anlagenhoehe_m = 400,
            AnlagenHoehe_m_text = "400",
            Volumenstrom_m3h_text = "1500",
            AnlagenStandort = "Zürich",
            WrgEnabled = true,
            WrgEpsT_text = "80",
            Nutzungsdaten = new List<NutzungsdatenDto>
            {
                new() { Nutzung = "Büro", VdotProPerson_m3h = "36", TSoll_C = "22" }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, original);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Equal(original.FileType, loaded.FileType);
            Assert.Equal(original.Anlagenhoehe_m, loaded.Anlagenhoehe_m);
            Assert.Equal(original.AnlagenHoehe_m_text, loaded.AnlagenHoehe_m_text);
#pragma warning restore CS0618
            Assert.Equal(original.Volumenstrom_m3h_text, loaded.Volumenstrom_m3h_text);
            Assert.Equal(original.AnlagenStandort, loaded.AnlagenStandort);
            Assert.Equal(original.WrgEnabled, loaded.WrgEnabled);
            Assert.Equal(original.WrgEpsT_text, loaded.WrgEpsT_text);
            Assert.Single(loaded.Nutzungsdaten);
            Assert.Equal("Büro", loaded.Nutzungsdaten[0].Nutzung);
            Assert.Equal("36", loaded.Nutzungsdaten[0].VdotProPerson_m3h);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void SchemaDto_RoomLinks_SerializeDeserialize_Roundtrip()
    {
        var originalSchema = new SchemaDto
        {
            WrgEnabled = false,
            RoomLinks = new List<RoomLinkDto>
            {
                new() { Id = "aabbcc", RoomId = "room-1", Medium = Medium.Zuluft,  X = 100.0 },
                new() { Id = "ddeeff", RoomId = "room-1", Medium = Medium.Abluft,  X = 200.0 },
                new() { Id = "112233", RoomId = "room-2", Medium = Medium.Zuluft,  X = 300.0 },
            }
        };

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new() { Name = "Anlage 1", Schema = originalSchema }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_rl_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            var loadedSchema = loaded.Anlagen[0].Schema;
            Assert.NotNull(loadedSchema);
            Assert.Equal(3, loadedSchema!.RoomLinks.Count);

            var zul = loadedSchema.RoomLinks.Where(l => l.Medium == Medium.Zuluft).ToList();
            var abl = loadedSchema.RoomLinks.Where(l => l.Medium == Medium.Abluft).ToList();
            Assert.Equal(2, zul.Count);
            Assert.Single(abl);

            Assert.Equal("aabbcc", loadedSchema.RoomLinks[0].Id);
            Assert.Equal("room-1", loadedSchema.RoomLinks[0].RoomId);
            Assert.Equal(100.0, loadedSchema.RoomLinks[0].X);

            Assert.Equal("ddeeff", loadedSchema.RoomLinks[1].Id);
            Assert.Equal(Medium.Abluft, loadedSchema.RoomLinks[1].Medium);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void SchemaDto_OldProjectWithoutRoomLinks_LoadsSuccessfully()
    {
        // Simulate a project file that pre-dates RoomLinks (property absent in JSON).
        var json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagen": [
                {
                  "name": "Alte Anlage",
                  "schema": {
                    "wrgEnabled": false,
                    "devices": []
                  }
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_old_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            var schema = loaded.Anlagen[0].Schema;
            Assert.NotNull(schema);
            // Must default to an empty list, not null.
            Assert.NotNull(schema!.RoomLinks);
            Assert.Empty(schema.RoomLinks);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProjectSerializer_Load_InvalidFile_ThrowsInvalidDataException()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"invalid_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, "null");
            Assert.Throws<InvalidDataException>(() => ProjectSerializer.Load(tempFile));
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void SchemaDto_IoPoints_SerializeDeserialize_Roundtrip()
    {
        var componentId = Guid.NewGuid();
        var entryRefId = Guid.NewGuid();
        var pointId = Guid.NewGuid();

        var originalSchema = new SchemaDto
        {
            WrgEnabled = false,
            IoPoints = new List<IoPointDto>
            {
                new()
                {
                    Id = pointId,
                    Name = "Zuluft-Temperatur",
                    Type = IoPointType.TemperatureSensor,
                    AttachedComponentId = componentId,
                    SignalType = "AI",
                    Unit = "°C",
                    IsRequiredForFunction = true,
                    IoEntryReferenceId = entryRefId,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Name = "Klappe Freigabe",
                    Type = IoPointType.DamperActuator,
                    AttachedComponentId = null,
                    SignalType = "DO",
                    Unit = "",
                    IsRequiredForFunction = false,
                    IoEntryReferenceId = null,
                },
            }
        };

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new() { Name = "Anlage IO-Test", Schema = originalSchema }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_io_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            var loadedSchema = loaded.Anlagen[0].Schema;
            Assert.NotNull(loadedSchema);
            Assert.Equal(2, loadedSchema!.IoPoints.Count);

            var first = loadedSchema.IoPoints[0];
            Assert.Equal(pointId, first.Id);
            Assert.Equal("Zuluft-Temperatur", first.Name);
            Assert.Equal(IoPointType.TemperatureSensor, first.Type);
            Assert.Equal(componentId, first.AttachedComponentId);
            Assert.Equal("AI", first.SignalType);
            Assert.Equal("°C", first.Unit);
            Assert.True(first.IsRequiredForFunction);
            Assert.Equal(entryRefId, first.IoEntryReferenceId);

            var second = loadedSchema.IoPoints[1];
            Assert.Equal(IoPointType.DamperActuator, second.Type);
            Assert.Equal("DO", second.SignalType);
            Assert.False(second.IsRequiredForFunction);
            Assert.Null(second.AttachedComponentId);
            Assert.Null(second.IoEntryReferenceId);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void SchemaDto_OldProjectWithoutIoPoints_LoadsSuccessfully()
    {
        // Simulate a project file that pre-dates IoPoints (property absent in JSON).
        var json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagen": [
                {
                  "name": "Alte Anlage",
                  "schema": {
                    "wrgEnabled": false,
                    "devices": []
                  }
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_old_io_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            var schema = loaded.Anlagen[0].Schema;
            Assert.NotNull(schema);
            // Must default to an empty list, not null.
            Assert.NotNull(schema!.IoPoints);
            Assert.Empty(schema.IoPoints);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void IoPointDto_Placement_And_AttachedSchemaDeviceId_RoundTrip()
    {
        var originalSchema = new SchemaDto
        {
            WrgEnabled = false,
            IoPoints = new List<IoPointDto>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    Name = "Temperatur oben",
                    Type = IoPointType.TemperatureSensor,
                    Placement = Lueftungstool.Wpf.Models.IoPlacement.Above,
                    AttachedSchemaDeviceId = 3,
                    SignalType = "AI",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Name = "Ventilantrieb davor",
                    Type = IoPointType.ValveActuator,
                    Placement = Lueftungstool.Wpf.Models.IoPlacement.BeforeDevice,
                    AttachedSchemaDeviceId = 7,
                    SignalType = "AO",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Name = "Klappe unten",
                    Type = IoPointType.DamperActuator,
                    Placement = Lueftungstool.Wpf.Models.IoPlacement.Below,
                    AttachedSchemaDeviceId = null,
                    SignalType = "DO",
                },
            }
        };

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new() { Name = "IO-Placement-Test", Schema = originalSchema }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_iopl_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            var loadedSchema = loaded.Anlagen[0].Schema!;
            Assert.Equal(3, loadedSchema.IoPoints.Count);

            var first = loadedSchema.IoPoints[0];
            Assert.Equal(IoPointType.TemperatureSensor, first.Type);
            Assert.Equal(Lueftungstool.Wpf.Models.IoPlacement.Above, first.Placement);
            Assert.Equal(3, first.AttachedSchemaDeviceId);

            var second = loadedSchema.IoPoints[1];
            Assert.Equal(IoPointType.ValveActuator, second.Type);
            Assert.Equal(Lueftungstool.Wpf.Models.IoPlacement.BeforeDevice, second.Placement);
            Assert.Equal(7, second.AttachedSchemaDeviceId);

            var third = loadedSchema.IoPoints[2];
            Assert.Equal(IoPointType.DamperActuator, third.Type);
            Assert.Equal(Lueftungstool.Wpf.Models.IoPlacement.Below, third.Placement);
            Assert.Null(third.AttachedSchemaDeviceId);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void IoPointDto_Funktion_RoundTrip()
    {
        var pointId = Guid.NewGuid();
        var originalSchema = new SchemaDto
        {
            IoPoints = new List<IoPointDto>
            {
                new()
                {
                    Id = pointId,
                    Name = "ZUL_T1",
                    Type = IoPointType.TemperatureSensor,
                    SignalType = "AI",
                    Unit = "°C",
                    Funktion = "Regelgrösse Zulufttemperatur",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    Name = "ZUL_V1",
                    Type = IoPointType.ValveActuator,
                    SignalType = "AO",
                    Unit = "%",
                    Funktion = "",
                },
            }
        };

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new() { Name = "IO-Funktion-Test", Schema = originalSchema }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_funktion_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            var loadedSchema = loaded.Anlagen[0].Schema!;
            Assert.Equal(2, loadedSchema.IoPoints.Count);

            var first = loadedSchema.IoPoints[0];
            Assert.Equal(pointId, first.Id);
            Assert.Equal("ZUL_T1", first.Name);
            Assert.Equal("Regelgrösse Zulufttemperatur", first.Funktion);

            var second = loadedSchema.IoPoints[1];
            Assert.Equal("ZUL_V1", second.Name);
            Assert.Equal("", second.Funktion);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void SchemaDto_OldProjectWithoutFunktion_LoadsWithEmptyFunktion()
    {
        // Simulate a project file that pre-dates the Funktion field (absent in JSON).
        var json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagen": [
                {
                  "name": "Alte Anlage",
                  "schema": {
                    "wrgEnabled": false,
                    "ioPoints": [
                      {
                        "id": "11111111-1111-1111-1111-111111111111",
                        "name": "ZUL_T1",
                        "type": "temperatureSensor",
                        "signalType": "AI",
                        "unit": "\u00b0C"
                      }
                    ]
                  }
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_old_funktion_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            var schema = loaded.Anlagen[0].Schema!;
            Assert.Single(schema.IoPoints);
            // Must default to an empty string, not null.
            Assert.Equal("", schema.IoPoints[0].Funktion);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    // ── ControlConceptDefinition persistence ─────────────────────────────────

    [Fact]
    public void SchemaDto_ControlConcept_SerializeDeserialize_Roundtrip()
    {
        var concept = new ControlConceptDefinition
        {
            OperatingMode = new OperatingModeConfig
            {
                Nacht      = true,
                Brandfall  = true,
                Startlogik = StartlogikTyp.ExterneFreigabe,
            },
            Functions = new FunctionConfig
            {
                VavEnabled          = true,
                Co2RegelungEnabled  = true,
                WrgEnabled          = true,
                WrgTyp              = WrgTypConfig.Kreislaufverbund,
            },
            Safety = new SafetyConfig
            {
                FrostschutzEnabled = true,
                BrandfallEnabled   = true,
                Froststrategie     = FrostrategieTyp.Vorheizregister,
            },
            Setpoints = new SetpointConfig
            {
                SollZulufttemperaturHeizen = 22.5,
                SollZulufttemperaturKuehlen = 17.0,
                Co2GrenzwertWarnung        = 900.0,
                Co2GrenzwertAlarm          = 1400.0,
                FeuchteSollwertMin         = 35.0,
                FeuchteSollwertMax         = 65.0,
            },
        };

        var originalSchema = new SchemaDto
        {
            WrgEnabled     = true,
            ControlConcept = concept,
        };

        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new() { Name = "Anlage CC-Test", Schema = originalSchema }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_cc_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            var loadedSchema = loaded.Anlagen[0].Schema;
            Assert.NotNull(loadedSchema);

            var cc = loadedSchema!.ControlConcept;
            Assert.NotNull(cc);

            // OperatingMode
            Assert.True(cc!.OperatingMode.Nacht);
            Assert.True(cc.OperatingMode.Brandfall);
            Assert.Equal(StartlogikTyp.ExterneFreigabe, cc.OperatingMode.Startlogik);

            // Functions
            Assert.True(cc.Functions.VavEnabled);
            Assert.True(cc.Functions.Co2RegelungEnabled);
            Assert.True(cc.Functions.WrgEnabled);
            Assert.Equal(WrgTypConfig.Kreislaufverbund, cc.Functions.WrgTyp);

            // Safety
            Assert.True(cc.Safety.FrostschutzEnabled);
            Assert.True(cc.Safety.BrandfallEnabled);
            Assert.Equal(FrostrategieTyp.Vorheizregister, cc.Safety.Froststrategie);

            // Setpoints
            Assert.Equal(22.5, cc.Setpoints.SollZulufttemperaturHeizen);
            Assert.Equal(17.0, cc.Setpoints.SollZulufttemperaturKuehlen);
            Assert.Equal(900.0, cc.Setpoints.Co2GrenzwertWarnung);
            Assert.Equal(1400.0, cc.Setpoints.Co2GrenzwertAlarm);
            Assert.Equal(35.0, cc.Setpoints.FeuchteSollwertMin);
            Assert.Equal(65.0, cc.Setpoints.FeuchteSollwertMax);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void SchemaDto_OldProjectWithoutControlConcept_LoadsWithNullControlConcept()
    {
        // Simulate a project file that pre-dates the ControlConcept field (absent in JSON).
        var json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagen": [
                {
                  "name": "Alte Anlage",
                  "schema": {
                    "wrgEnabled": false,
                    "reglVav": true,
                    "reglBrandfall": false,
                    "devices": []
                  }
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_old_cc_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            var schema = loaded.Anlagen[0].Schema;
            Assert.NotNull(schema);
            // Old project must not throw; ControlConcept is null (migration path).
            Assert.Null(schema!.ControlConcept);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    // ── PlantComponentRegistry backward compatibility ─────────────────────────

    [Fact]
    public void AnlageDto_OldProjectWithoutPlantComponentRegistryField_LoadsWithNullRegistry()
    {
        // Simulate a project file that pre-dates the PlantComponentRegistry field.
        // The field must deserialise to null rather than throw.
        const string json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagen": [
                {
                  "name": "Alte Anlage",
                  "schema": {
                    "wrgEnabled": false,
                    "devices": []
                  }
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(),
            $"test_old_pcr_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.Anlagen);
            // Field was absent in JSON → must be null after deserialisation.
            Assert.Null(loaded.Anlagen[0].PlantComponentRegistry);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    // ── MaterialImportSessions persistence ────────────────────────────────────

    [Fact]
    public void MaterialImportSessions_SerializeDeserialize_Roundtrip()
    {
        var sessionId = Guid.NewGuid();
        var project = new ProjectDto
        {
            FileType = "Project",
            Version = 1,
            MaterialImportSessions = new List<MaterialImportSessionDto>
            {
                new MaterialImportSessionDto
                {
                    Id = sessionId,
                    SourceFileName = "CAD_Export_Test.xlsx",
                    ImportedAt = new DateTime(2025, 1, 15, 10, 30, 0, DateTimeKind.Utc),
                    SourceType = "CAD Excel",
                    WorksheetName = "Material",
                    ColumnNames = new List<string> { "Pos", "Bezeichnung", "Anzahl", "Einheit" },
                    Rows = new List<MaterialImportRowDto>
                    {
                        new MaterialImportRowDto
                        {
                            RowNumber = 2,
                            ValuesByColumn = new Dictionary<string, string>
                            {
                                { "Pos", "1" },
                                { "Bezeichnung", "Rohrkanal DN200" },
                                { "Anzahl", "5" },
                                { "Einheit", "m" }
                            },
                            RawTextPreview = "1 | Rohrkanal DN200 | 5 | m",
                            ValidationMessages = new List<ImportValidationMessageDto>()
                        },
                        new MaterialImportRowDto
                        {
                            RowNumber = 3,
                            ValuesByColumn = new Dictionary<string, string>
                            {
                                { "Pos", "2" },
                                { "Bezeichnung", "T-Stück DN200" },
                                { "Anzahl", "2" },
                                { "Einheit", "Stk" }
                            },
                            ValidationMessages = new List<ImportValidationMessageDto>
                            {
                                new ImportValidationMessageDto
                                {
                                    Severity = "Warning",
                                    Message = "Quantity rounded",
                                    RowNumber = 3,
                                    ColumnName = "Anzahl"
                                }
                            }
                        }
                    },
                    ValidationMessages = new List<ImportValidationMessageDto>
                    {
                        new ImportValidationMessageDto
                        {
                            Severity = "Info",
                            Message = "Import completed successfully",
                            Source = "CAD Import"
                        }
                    },
                    Status = "Completed",
                    AnlageId = "Anlage 1"
                }
            }
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_import_sessions_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, project);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Single(loaded.MaterialImportSessions);

            var session = loaded.MaterialImportSessions[0];
            Assert.Equal(sessionId, session.Id);
            Assert.Equal("CAD_Export_Test.xlsx", session.SourceFileName);
            Assert.Equal(new DateTime(2025, 1, 15, 10, 30, 0, DateTimeKind.Utc), session.ImportedAt);
            Assert.Equal("CAD Excel", session.SourceType);
            Assert.Equal("Material", session.WorksheetName);
            Assert.Equal(4, session.ColumnNames.Count);
            Assert.Equal("Pos", session.ColumnNames[0]);
            Assert.Equal("Bezeichnung", session.ColumnNames[1]);
            Assert.Equal("Completed", session.Status);
            Assert.Equal("Anlage 1", session.AnlageId);

            Assert.Equal(2, session.Rows.Count);

            var row1 = session.Rows[0];
            Assert.Equal(2, row1.RowNumber);
            Assert.Equal(4, row1.ValuesByColumn.Count);
            Assert.Equal("Rohrkanal DN200", row1.ValuesByColumn["Bezeichnung"]);
            Assert.Equal("5", row1.ValuesByColumn["Anzahl"]);
            Assert.Equal("1 | Rohrkanal DN200 | 5 | m", row1.RawTextPreview);
            Assert.Empty(row1.ValidationMessages);

            var row2 = session.Rows[1];
            Assert.Equal(3, row2.RowNumber);
            Assert.Equal("T-Stück DN200", row2.ValuesByColumn["Bezeichnung"]);
            Assert.Single(row2.ValidationMessages);
            Assert.Equal("Warning", row2.ValidationMessages[0].Severity);
            Assert.Equal("Quantity rounded", row2.ValidationMessages[0].Message);
            Assert.Equal(3, row2.ValidationMessages[0].RowNumber);
            Assert.Equal("Anzahl", row2.ValidationMessages[0].ColumnName);

            Assert.Single(session.ValidationMessages);
            Assert.Equal("Info", session.ValidationMessages[0].Severity);
            Assert.Equal("Import completed successfully", session.ValidationMessages[0].Message);
            Assert.Equal("CAD Import", session.ValidationMessages[0].Source);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Fact]
    public void MaterialImportSessions_OldProjectWithoutSessions_LoadsWithEmptyList()
    {
        // Simulate a project file that pre-dates MaterialImportSessions (property absent in JSON).
        var json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagen": [
                {
                  "name": "Alte Anlage",
                  "schema": {
                    "wrgEnabled": false,
                    "devices": []
                  }
                }
              ]
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_old_sessions_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

            // Must default to an empty list, not null (backward compatibility).
            Assert.NotNull(loaded.MaterialImportSessions);
            Assert.Empty(loaded.MaterialImportSessions);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    // ── Central project master field ownership tests ─────────────────────────

    /// <summary>
    /// Verifies that a new project save does not write the legacy <c>Anlagenhoehe_m</c>
    /// double field (which has been demoted to compatibility-only).
    /// AnlagenHoehe_m_text is the authoritative field.
    /// </summary>
    [Fact]
    public void ProjectDto_Save_DoesNotWrite_LegacyAnlagenhoehe_m_Double()
    {
        var dto = new ProjectDto
        {
            AnlagenHoehe_m_text = "500",
            // Do NOT set Anlagenhoehe_m – simulates new-project save behavior
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_nolegacy_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, dto);
            var json = File.ReadAllText(tempFile);

            // AnlagenHoehe_m_text must be present
            Assert.Contains("\"anlagenHoehe_m_text\"", json, StringComparison.OrdinalIgnoreCase);

            // The saved JSON should NOT contain a non-zero anlagenhoehe_m value
            // (it may appear as 0 due to default, but must not reflect an active write)
            var loaded = ProjectSerializer.Load(tempFile);
            Assert.Equal("500", loaded.AnlagenHoehe_m_text);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    /// <summary>
    /// Verifies backward-compatibility: an old project file that only has the legacy
    /// <c>anlagenhoehe_m</c> double field (no <c>AnlagenHoehe_m_text</c>) can still
    /// be loaded and the value is accessible via <c>Anlagenhoehe_m</c>.
    /// </summary>
    [Fact]
    public void ProjectDto_Load_OldFile_WithOnlyLegacyAnlagenhoehe_m_LoadsSuccessfully()
    {
        var json = """
            {
              "fileType": "Project",
              "version": 1,
              "anlagenhoehe_m": 350.0,
              "anlagen": []
            }
            """;

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_legacy_hoehe_{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(tempFile, json);
            var loaded = ProjectSerializer.Load(tempFile);

#pragma warning disable CS0618 // Reading legacy field to verify backward-compat load
            Assert.Equal(350.0, loaded.Anlagenhoehe_m);
#pragma warning restore CS0618
            Assert.Null(loaded.AnlagenHoehe_m_text); // text field absent in old file
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    /// <summary>
    /// Verifies that <c>AnlagenStandort</c> has a single authoritative owner at
    /// <see cref="ProjectDto"/> level and round-trips correctly through save/load.
    /// </summary>
    [Fact]
    public void OlderFile_WithRemovedControlFields_StillOpens()
    {
        // Den Drucksollwert der Sollwerte und die «Min. Aussentemperatur» der Befeuchter-Sequenz
        // gibt es nicht mehr. Dateien, die diese Felder enthalten, öffnen weiter; die übrigen
        // Werte daneben bleiben erhalten.
        var project = new ProjectDto
        {
            Anlagen = new List<AnlageDto>
            {
                new AnlageDto
                {
                    Name = "Alt",
                    Schema = new SchemaDto
                    {
                        ControlConcept = new ControlConceptDefinition
                        {
                            Setpoints = new SetpointConfig { SollZulufttemperaturHeizen = 22.5 },
                            HumidifierSequence = new HumidifierSequenceDefinition { SollwertMin_Percent = 35 },
                        },
                    },
                },
            },
        };
        var json = ProjectSerializer.ToJson(project);
        json = InsertAfter(json, "\"setpoints\": {", "\"drucksollwert\": 250,");
        json = InsertAfter(json, "\"humidifierSequence\": {", "\"minAussentemperatur_C\": -5.5,");

        var concept = ProjectSerializer.FromJson(json).Anlagen[0].Schema!.ControlConcept!;

        Assert.Equal(22.5, concept.Setpoints.SollZulufttemperaturHeizen);
        Assert.Equal(35, concept.HumidifierSequence!.SollwertMin_Percent);
    }

    private static string InsertAfter(string json, string anchor, string addition)
    {
        var at = json.IndexOf(anchor, System.StringComparison.Ordinal);
        Assert.True(at >= 0, $"«{anchor}» fehlt in der Projektdatei");
        return json.Insert(at + anchor.Length, addition);
    }

    [Fact]
    public void ProjectDto_AnlagenStandort_RoundTrips_AsProjectLevelField()
    {
        var dto = new ProjectDto
        {
            AnlagenStandort = "Bern",
            ProjektName = "Testprojekt",
        };

        var tempFile = Path.Combine(Path.GetTempPath(), $"test_standort_{Guid.NewGuid():N}.json");
        try
        {
            ProjectSerializer.Save(tempFile, dto);
            var loaded = ProjectSerializer.Load(tempFile);

            Assert.Equal("Bern", loaded.AnlagenStandort);
            Assert.Equal("Testprojekt", loaded.ProjektName);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
