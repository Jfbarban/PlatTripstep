namespace ClubResenas.Application.Abstractions;

public interface IDirectorioUsuarios
{
    /// <summary>Devuelve un diccionario id de usuario → correo.</summary>
    Task<Dictionary<string, string>> ObtenerCorreosAsync(
        IEnumerable<string> usuarioIds, CancellationToken ct = default);
}