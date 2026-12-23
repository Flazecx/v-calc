using Lueftungstool.Wpf.Services.Rooms;

namespace Lueftungstool.Tests;

/// <summary>Tests für den Raum-Import-Parser (Zwischenablage/CSV → ParsedRoom).</summary>
public class RoomImportParserTests
{
    [Fact]
    public void Parse_TabSeparated_WithHeader_SkipsHeaderAndParsesRows()
    {
        var text =
            "Raum\tNutzung\tFläche [m²]\tPersonen\tVolumen [m³]\n" +
            "Büro 1\tBüro\t20\t2\t60\n" +
            "Sitzung\tBesprechung\t35\t8\t105\n";

        var rooms = RoomImportParser.Parse(text);

        Assert.Equal(2, rooms.Count);
        Assert.Equal("Büro 1", rooms[0].Name);
        Assert.Equal("Büro", rooms[0].Nutzung);
        Assert.Equal(20, rooms[0].Area_m2);
        Assert.Equal(2, rooms[0].Persons);
        Assert.Equal(60, rooms[0].Volume_m3);
        Assert.Equal("Sitzung", rooms[1].Name);
        Assert.Equal(8, rooms[1].Persons);
    }

    [Fact]
    public void Parse_SemicolonCsv_WithDecimalComma()
    {
        var text = "Lager;Lager;12,5;0";
        var room = Assert.Single(RoomImportParser.Parse(text));

        Assert.Equal("Lager", room.Name);
        Assert.Equal(12.5, room.Area_m2);
        Assert.Equal(0, room.Persons);
        Assert.Null(room.Volume_m3);
    }

    [Fact]
    public void Parse_MissingTrailingColumns_YieldsNulls()
    {
        var room = Assert.Single(RoomImportParser.Parse("Flur"));
        Assert.Equal("Flur", room.Name);
        Assert.Null(room.Nutzung);
        Assert.Null(room.Area_m2);
        Assert.Null(room.Persons);
    }

    [Fact]
    public void Parse_EmptyOrWhitespace_ReturnsEmpty()
    {
        Assert.Empty(RoomImportParser.Parse(""));
        Assert.Empty(RoomImportParser.Parse("   \n  \n"));
        Assert.Empty(RoomImportParser.Parse(null));
    }

    [Fact]
    public void Parse_SkipsBlankLines_AndRowsWithoutName()
    {
        var text = "Büro\tBüro\t20\t2\n\n\tBüro\t10\t1\n";
        // Zeile 2 leer, Zeile 3 ohne Name → nur 1 Raum.
        Assert.Single(RoomImportParser.Parse(text));
    }
}
