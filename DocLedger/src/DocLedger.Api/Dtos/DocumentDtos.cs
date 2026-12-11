using System.ComponentModel.DataAnnotations;
using DocLedger.Core.Entities;
using DocLedger.Core.Extraction;

namespace DocLedger.Api.Dtos;

public sealed class CreateFieldRequest
{
    [Required, StringLength(100, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [StringLength(300)]
    public string? Hint { get; init; }

    public FieldKind Kind { get; init; } = FieldKind.Money;

    public bool IsAdditive { get; init; }
}

public sealed record FieldResponse(int Id, string Name, string? Hint, FieldKind Kind, bool IsAdditive)
{
    public static FieldResponse From(FieldDefinition f) => new(f.Id, f.Name, f.Hint, f.Kind, f.IsAdditive);
}

public sealed record SetDateRequest(DateOnly? DocumentDate);

public sealed record ValueResponse(
    int FieldId, string Field, FieldKind Kind, string RawText, decimal? Number, DateOnly? Date,
    string SourceLine, int Page);

public sealed record DocumentResponse(
    int Id, string FileName, int PageCount, DateOnly? DocumentDate, DateTime UploadedAtUtc,
    IReadOnlyList<ValueResponse> Values)
{
    public static DocumentResponse From(Document d) => new(
        d.Id, d.FileName, d.PageCount, d.DocumentDate, d.UploadedAtUtc,
        d.Values.OrderBy(v => v.FieldDefinitionId).Select(v => new ValueResponse(
            v.FieldDefinitionId, v.Field.Name, v.Field.Kind, v.RawText,
            v.ScaledValue is { } s ? ValueParser.FromScaled(s) : null,
            v.DateValue, v.SourceLine, v.Page)).ToList());
}
