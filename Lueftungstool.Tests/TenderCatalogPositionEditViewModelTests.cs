using Lueftungstool.Core.Domain.Tender;
using Lueftungstool.Wpf.ViewModels.Tender;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Lueftungstool.Tests;

/// <summary>
/// Unit tests for <see cref="TenderCatalogPositionEditViewModel"/>.
/// </summary>
public class TenderCatalogPositionEditViewModelTests
{
    // ── LoadFrom / ApplyTo ────────────────────────────────────────────────────

    [Fact]
    public void LoadFrom_PopulatesAllFields()
    {
        var position = new TenderCatalogPosition
        {
            PositionNumber  = "P-001",
            BkpCode         = "451",
            NpkChapterHint  = "NPK-3",
            Title           = "Heat exchanger",
            TenderText      = "Liefern und montieren.",
            Unit            = "St",
            DefaultQuantity = 2.5,
            PrintRemarks    = "Printed note",
            InternalRemarks = "Internal note",
            Tags            = new List<string> { "Filter", "HX" },
            IsFavorite      = true,
            IsArchived      = false
        };

        var vm = new TenderCatalogPositionEditViewModel();
        vm.LoadFrom(position);

        Assert.Equal("P-001", vm.PositionNumber);
        Assert.Equal("451", vm.BkpCode);
        Assert.Equal("NPK-3", vm.NpkChapterHint);
        Assert.Equal("Heat exchanger", vm.Title);
        Assert.Equal("Liefern und montieren.", vm.TenderText);
        Assert.Equal("St", vm.Unit);
        Assert.Equal("Printed note", vm.PrintRemarks);
        Assert.Equal("Internal note", vm.InternalRemarks);
        Assert.True(vm.IsFavorite);
        Assert.False(vm.IsArchived);
    }

    [Fact]
    public void LoadFrom_DefaultQuantity_AppearsInText()
    {
        var position = new TenderCatalogPosition { DefaultQuantity = 3.5 };
        var vm = new TenderCatalogPositionEditViewModel();
        vm.LoadFrom(position);

        Assert.NotEmpty(vm.DefaultQuantityText);
    }

    [Fact]
    public void LoadFrom_NullDefaultQuantity_EmptyText()
    {
        var position = new TenderCatalogPosition { DefaultQuantity = null };
        var vm = new TenderCatalogPositionEditViewModel();
        vm.LoadFrom(position);

        Assert.Equal("", vm.DefaultQuantityText);
    }

    [Fact]
    public void LoadFrom_Tags_MappedToCommaSeparatedText()
    {
        var position = new TenderCatalogPosition
        {
            Tags = new List<string> { "Filter", "Lüftungsgerät" }
        };
        var vm = new TenderCatalogPositionEditViewModel();
        vm.LoadFrom(position);

        Assert.Contains("Filter", vm.TagsText);
        Assert.Contains("Lüftungsgerät", vm.TagsText);
    }

    [Fact]
    public void ApplyTo_WritesAllFieldsBack()
    {
        var vm = new TenderCatalogPositionEditViewModel
        {
            PositionNumber   = "P-001",
            BkpCode          = "451",
            NpkChapterHint   = "NPK-3",
            Title            = "Heat exchanger",
            TenderText       = "Liefern.",
            Unit             = "St",
            DefaultQuantityText = "2",
            PrintRemarks     = "Remark",
            InternalRemarks  = "Internal",
            TagsText         = "Filter, HX",
            IsFavorite       = true,
            IsArchived       = false
        };

        var position = new TenderCatalogPosition();
        vm.ApplyTo(position);

        Assert.Equal("P-001", position.PositionNumber);
        Assert.Equal("451", position.BkpCode);
        Assert.Equal("NPK-3", position.NpkChapterHint);
        Assert.Equal("Heat exchanger", position.Title);
        Assert.Equal("Liefern.", position.TenderText);
        Assert.Equal("St", position.Unit);
        Assert.Equal(2.0, position.DefaultQuantity);
        Assert.Equal("Remark", position.PrintRemarks);
        Assert.Equal("Internal", position.InternalRemarks);
        Assert.Contains("Filter", position.Tags);
        Assert.Contains("HX", position.Tags);
        Assert.True(position.IsFavorite);
        Assert.False(position.IsArchived);
    }

    [Fact]
    public void ApplyTo_EmptyDefaultQuantityText_SetsNullQuantity()
    {
        var vm = new TenderCatalogPositionEditViewModel { DefaultQuantityText = "" };
        var position = new TenderCatalogPosition();

        vm.ApplyTo(position);

        Assert.Null(position.DefaultQuantity);
    }

    [Fact]
    public void ApplyTo_TagsText_ParsesCommaSeparated()
    {
        var vm = new TenderCatalogPositionEditViewModel
        {
            TagsText = "Filter, Lüftungsgerät, Dämmung"
        };
        var position = new TenderCatalogPosition();
        vm.ApplyTo(position);

        Assert.Equal(3, position.Tags.Count);
        Assert.Contains("Filter", position.Tags);
        Assert.Contains("Lüftungsgerät", position.Tags);
        Assert.Contains("Dämmung", position.Tags);
    }

    [Fact]
    public void ApplyTo_TagsText_TrimsWhitespace()
    {
        var vm = new TenderCatalogPositionEditViewModel
        {
            TagsText = "  Filter  ,  HX  "
        };
        var position = new TenderCatalogPosition();
        vm.ApplyTo(position);

        Assert.Contains("Filter", position.Tags);
        Assert.Contains("HX", position.Tags);
    }

    [Fact]
    public void ApplyTo_TagsText_IgnoresEmptyEntries()
    {
        var vm = new TenderCatalogPositionEditViewModel
        {
            TagsText = "Filter,,HX,"
        };
        var position = new TenderCatalogPosition();
        vm.ApplyTo(position);

        Assert.Equal(2, position.Tags.Count);
    }

    [Fact]
    public void ApplyTo_EmptyOptionalFields_SetsNullOnPosition()
    {
        var vm = new TenderCatalogPositionEditViewModel
        {
            NpkChapterHint  = "",
            PrintRemarks    = "",
            InternalRemarks = ""
        };
        var position = new TenderCatalogPosition();
        vm.ApplyTo(position);

        Assert.Null(position.NpkChapterHint);
        Assert.Null(position.PrintRemarks);
        Assert.Null(position.InternalRemarks);
    }

    // ── Validate ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_AllRequiredFieldsFilled_ReturnsTrue()
    {
        var vm = MakeValidVm();

        Assert.True(vm.Validate());
    }

    [Fact]
    public void Validate_EmptyPositionNumber_ReturnsFalseWithError()
    {
        var vm = MakeValidVm();
        vm.PositionNumber = "";

        Assert.False(vm.Validate());
        Assert.NotEmpty(vm.PositionNumberError);
    }

    [Fact]
    public void Validate_EmptyBkpCode_ReturnsFalseWithError()
    {
        var vm = MakeValidVm();
        vm.BkpCode = "";

        Assert.False(vm.Validate());
        Assert.NotEmpty(vm.BkpCodeError);
    }

    [Fact]
    public void Validate_EmptyTitle_ReturnsFalseWithError()
    {
        var vm = MakeValidVm();
        vm.Title = "";

        Assert.False(vm.Validate());
        Assert.NotEmpty(vm.TitleError);
    }

    [Fact]
    public void Validate_EmptyTenderText_ReturnsFalseWithError()
    {
        var vm = MakeValidVm();
        vm.TenderText = "";

        Assert.False(vm.Validate());
        Assert.NotEmpty(vm.TenderTextError);
    }

    [Fact]
    public void Validate_EmptyUnit_ReturnsFalseWithError()
    {
        var vm = MakeValidVm();
        vm.Unit = "";

        Assert.False(vm.Validate());
        Assert.NotEmpty(vm.UnitError);
    }

    [Fact]
    public void Validate_NegativeDefaultQuantity_ReturnsFalseWithError()
    {
        var vm = MakeValidVm();
        vm.DefaultQuantityText = "-1";

        Assert.False(vm.Validate());
        Assert.NotEmpty(vm.DefaultQuantityError);
    }

    [Fact]
    public void Validate_ZeroDefaultQuantity_ReturnsTrue()
    {
        var vm = MakeValidVm();
        vm.DefaultQuantityText = "0";

        Assert.True(vm.Validate());
        Assert.Empty(vm.DefaultQuantityError);
    }

    [Fact]
    public void Validate_EmptyDefaultQuantity_ReturnsTrue()
    {
        var vm = MakeValidVm();
        vm.DefaultQuantityText = "";

        Assert.True(vm.Validate());
        Assert.Empty(vm.DefaultQuantityError);
    }

    [Fact]
    public void Validate_NonNumericDefaultQuantity_ReturnsFalseWithError()
    {
        var vm = MakeValidVm();
        vm.DefaultQuantityText = "abc";

        Assert.False(vm.Validate());
        Assert.NotEmpty(vm.DefaultQuantityError);
    }

    [Fact]
    public void Validate_ValidData_ClearsAllErrorMessages()
    {
        var vm = MakeValidVm();
        // First trigger errors
        vm.PositionNumber = "";
        vm.Validate();
        Assert.NotEmpty(vm.PositionNumberError);

        // Fix and re-validate
        vm.PositionNumber = "P-001";
        vm.Validate();
        Assert.Empty(vm.PositionNumberError);
    }

    // ── SaveCommand ───────────────────────────────────────────────────────────

    [Fact]
    public void SaveCommand_ValidData_SetsIsSavedTrue()
    {
        var vm = MakeValidVm();
        bool closeCalled = false;
        vm.RequestClose += (_, _) => closeCalled = true;

        vm.SaveCommand.Execute(null);

        Assert.True(vm.IsSaved);
        Assert.True(closeCalled);
    }

    [Fact]
    public void SaveCommand_InvalidData_DoesNotSetIsSaved()
    {
        var vm = MakeValidVm();
        vm.PositionNumber = ""; // invalid
        bool closeCalled = false;
        vm.RequestClose += (_, _) => closeCalled = true;

        vm.SaveCommand.Execute(null);

        Assert.False(vm.IsSaved);
        Assert.False(closeCalled);
    }

    // ── CancelCommand ─────────────────────────────────────────────────────────

    [Fact]
    public void CancelCommand_SetsIsSavedFalse()
    {
        var vm = MakeValidVm();
        bool closeCalled = false;
        vm.RequestClose += (_, _) => closeCalled = true;

        vm.CancelCommand.Execute(null);

        Assert.False(vm.IsSaved);
        Assert.True(closeCalled);
    }

    // ── DuplicatePositionNumberWarning ────────────────────────────────────────

    [Fact]
    public void Validate_NoDuplicate_WarningIsEmpty()
    {
        var vm = MakeValidVm();
        vm.ExistingPositionNumbers = new List<string> { "P-002", "P-003" };

        vm.Validate();

        Assert.Empty(vm.DuplicatePositionNumberWarning);
    }

    [Fact]
    public void Validate_DuplicatePositionNumber_SetsWarning()
    {
        var vm = MakeValidVm();
        vm.ExistingPositionNumbers = new List<string> { "P-001", "P-002" }; // P-001 is same as vm.PositionNumber

        vm.Validate();

        Assert.NotEmpty(vm.DuplicatePositionNumberWarning);
        Assert.Contains("Positionsnummer", vm.DuplicatePositionNumberWarning);
    }

    [Fact]
    public void Validate_DuplicatePositionNumber_CaseInsensitive()
    {
        var vm = MakeValidVm(); // PositionNumber = "P-001"
        vm.ExistingPositionNumbers = new List<string> { "p-001" }; // lowercase duplicate

        vm.Validate();

        Assert.NotEmpty(vm.DuplicatePositionNumberWarning);
    }

    [Fact]
    public void Validate_DuplicatePositionNumber_DoesNotBlockSaving()
    {
        var vm = MakeValidVm();
        vm.ExistingPositionNumbers = new List<string> { "P-001" }; // duplicate

        bool result = vm.Validate();

        // Duplicate warning is non-blocking — validation must still return true
        Assert.True(result);
    }

    [Fact]
    public void Validate_EmptyPositionNumber_ClearsWarning()
    {
        var vm = MakeValidVm();
        vm.ExistingPositionNumbers = new List<string> { "P-001" };
        vm.PositionNumber = ""; // empty — error, not a duplicate

        vm.Validate();

        // When PositionNumber is empty, error takes precedence; warning is cleared
        Assert.Empty(vm.DuplicatePositionNumberWarning);
        Assert.NotEmpty(vm.PositionNumberError);
    }

    [Fact]
    public void Validate_NoExistingPositionNumbers_NoWarning()
    {
        var vm = MakeValidVm();
        vm.ExistingPositionNumbers = null; // not set

        vm.Validate();

        Assert.Empty(vm.DuplicatePositionNumberWarning);
    }

    [Fact]
    public void Validate_DuplicateFixed_WarningCleared()
    {
        var vm = MakeValidVm(); // P-001
        vm.ExistingPositionNumbers = new List<string> { "P-001" };
        vm.Validate();
        Assert.NotEmpty(vm.DuplicatePositionNumberWarning);

        // Change to a unique number and re-validate
        vm.PositionNumber = "P-999";
        vm.Validate();
        Assert.Empty(vm.DuplicatePositionNumberWarning);
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    private static TenderCatalogPositionEditViewModel MakeValidVm()
        => new()
        {
            PositionNumber = "P-001",
            BkpCode        = "451",
            Title          = "Heat exchanger",
            TenderText     = "Liefern und montieren.",
            Unit           = "St"
        };
}
