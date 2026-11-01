using ClubResenas.Application.Abstractions;
using ClubResenas.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClubResenas.Infrastructure.Identity;

public class DirectorioUsuarios : IDirectorioUsuarios
{
    private readonly AppDbContext _db;

    public DirectorioUsuarios(AppDbContext db) => _db = db;

    public async Task<Dictionary<string, string>> ObtenerCorreosAsync(
        IEnumerable<string> usuarioIds, CancellationToken ct = default)
    {
        var ids = usuarioIds.Distinct().ToList();

        return await _db.Users
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Email ?? u.UserName ?? "", ct);
    }
}