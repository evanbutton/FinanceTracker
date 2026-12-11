using DocLedger.Core.Entities;
using DocLedger.Core.Interfaces;
using DocLedger.Core.Models;
using DocLedger.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocLedger.Infrastructure.Services;

public class FieldService(AppDbContext db) : IFieldService
{
    public async Task<IReadOnlyList<FieldDefinition>> GetAsync(int ownerId, CancellationToken ct = default) =>
        await db.Fields.AsNoTracking().Where(f => f.OwnerId == ownerId).OrderBy(f => f.Id).ToListAsync(ct);

    public async Task<FieldDefinition> CreateAsync(
        int ownerId, string name, string? hint, FieldKind kind, bool isAdditive, CancellationToken ct = default)
    {
        name = name.Trim();
        var lower = name.ToLower();
        if (await db.Fields.AnyAsync(f => f.OwnerId == ownerId && f.Name.ToLower() == lower, ct))
            throw new DuplicateException("You already track a field with that name.");

        var field = new FieldDefinition
        {
            OwnerId = ownerId,
            Name = name,
            Hint = string.IsNullOrWhiteSpace(hint) ? null : hint.Trim(),
            Kind = kind,
            IsAdditive = isAdditive && kind is FieldKind.Money or FieldKind.Number
        };
        db.Fields.Add(field);
        await db.SaveChangesAsync(ct);
        return field;
    }

    public async Task<bool> DeleteAsync(int ownerId, int id, CancellationToken ct = default)
    {
        var field = await db.Fields.FirstOrDefaultAsync(f => f.Id == id && f.OwnerId == ownerId, ct);
        if (field is null)
            return false;

        db.Fields.Remove(field);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task SeedDefaultsAsync(int ownerId, CancellationToken ct = default)
    {
        db.Fields.AddRange(
            new FieldDefinition { OwnerId = ownerId, Name = "Net Pay", Kind = FieldKind.Money, IsAdditive = true },
            new FieldDefinition { OwnerId = ownerId, Name = "Total Amount Due", Kind = FieldKind.Money, IsAdditive = true },
            new FieldDefinition { OwnerId = ownerId, Name = "Ending Balance", Kind = FieldKind.Money });
        await db.SaveChangesAsync(ct);
    }
}
