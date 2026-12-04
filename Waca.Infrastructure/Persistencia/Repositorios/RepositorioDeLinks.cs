using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Waca.Application.Grupos;
using Waca.Infrastructure.Persistencia.Entidades;

namespace Waca.Infrastructure.Persistencia.Repositorios;

/// <summary>O token é procurado pelo hash; a cópia para reexibir o link fica cifrada.</summary>
public sealed class RepositorioDeLinks(WacaDbContext contexto, IDataProtectionProvider protecao) : IRepositorioDeLinks
{
    private readonly IDataProtector _protetor = protecao.CreateProtector("Waca.LinksDeConvite.v1");

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public async Task<LinkDeConvite?> ObterVigenteAsync(string tipo, Guid grupoId, Guid criadoPor, DateTimeOffset agora, CancellationToken ct)
    {
        var instante = agora.ToUniversalTime();
        var l = await contexto.LinksDeConvite.AsNoTracking()
            .Where(x => x.Tipo == tipo && x.GrupoId == grupoId && x.CriadoPor == criadoPor && x.RevogadoEm == null && x.ExpiraEm > instante)
            .OrderByDescending(x => x.CriadoEm)
            .FirstOrDefaultAsync(ct);
        return l is null ? null : new LinkDeConvite(l.Id, _protetor.Unprotect(l.TokenCifrado), l.Cota, l.ExpiraEm, l.Usos);
    }

    public async Task<LinkDeConvite> CriarAsync(string tipo, Guid grupoId, decimal? cota, Guid criadoPor, DateTimeOffset agora, DateTimeOffset expiraEm, CancellationToken ct)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var id = Guid.CreateVersion7();
        contexto.LinksDeConvite.Add(new LinkDeConviteRegistro
        {
            Id = id, Tipo = tipo, GrupoId = grupoId, TokenHash = Hash(token), TokenCifrado = _protetor.Protect(token), Cota = cota,
            CriadoPor = criadoPor, CriadoEm = agora.ToUniversalTime(), ExpiraEm = expiraEm.ToUniversalTime(),
        });
        await contexto.SaveChangesAsync(ct);
        contexto.ChangeTracker.Clear();
        return new LinkDeConvite(id, token, cota, expiraEm, 0);
    }

    public async Task RevogarAsync(string tipo, Guid grupoId, Guid? criadoPor, DateTimeOffset agora, CancellationToken ct)
    {
        var instante = agora.ToUniversalTime();
        await contexto.LinksDeConvite
            .Where(x => x.Tipo == tipo && x.GrupoId == grupoId && x.RevogadoEm == null && (criadoPor == null || x.CriadoPor == criadoPor))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevogadoEm, instante), ct);
    }

    public async Task<LinkGravado?> PorTokenAsync(string token, DateTimeOffset agora, CancellationToken ct)
    {
        var hash = Hash(token);
        var instante = agora.ToUniversalTime();
        var l = await contexto.LinksDeConvite.AsNoTracking().SingleOrDefaultAsync(x => x.TokenHash == hash && x.RevogadoEm == null && x.ExpiraEm > instante, ct);
        return l is null ? null : new LinkGravado(l.Id, l.Tipo, l.GrupoId, l.Cota, l.CriadoPor, l.ExpiraEm);
    }

    public async Task ContarUsoAsync(Guid linkId, CancellationToken ct) =>
        await contexto.LinksDeConvite.Where(x => x.Id == linkId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Usos, x => x.Usos + 1), ct);
}
