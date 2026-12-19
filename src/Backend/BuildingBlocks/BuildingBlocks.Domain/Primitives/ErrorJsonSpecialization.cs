using System.Text.Json;

namespace BuildingBlocks.Domain.Primitives;

/// <summary>
/// Gancho para o módulo dono de um <see cref="Error"/> derivado reconstruir a instância ao ler o JSON do <see cref="Result{TValue}"/>.
/// </summary>
public static class ErrorJsonSpecialization
{
    /// <summary>
    /// Obtém ou define o resolvedor. Recebe o erro já lido como <see cref="Error"/> e o objeto JSON original.
    /// </summary>
    public static Func<Error, JsonElement, Error?>? Resolve { get; set; }

    /// <summary>
    /// Tenta substituir <paramref name="error"/> pela especialização registrada.
    /// </summary>
    /// <param name="error">Erro base desserializado.</param>
    /// <param name="element">Objeto JSON do erro.</param>
    /// <returns>A especialização, ou <paramref name="error"/> quando não houver resolvedor.</returns>
    public static Error Apply(Error error, JsonElement element)
    {
        var resolved = Resolve?.Invoke(error, element);
        return resolved ?? error;
    }
}
