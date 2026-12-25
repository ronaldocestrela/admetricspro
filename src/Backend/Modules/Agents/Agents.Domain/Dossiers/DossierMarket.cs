using Agents.Domain;
using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Dossiers;

/// <summary>
/// Praça do cliente. O país é obrigatório; a cidade é opcional.
/// </summary>
public sealed class DossierMarket : ValueObject
{
    private DossierMarket(string country, string? city)
    {
        Country = country;
        City = city;
    }

    /// <summary>
    /// Obtém o país em texto livre, já aparado.
    /// </summary>
    public string Country { get; }

    /// <summary>
    /// Obtém a cidade, já aparada, ou nulo quando o briefing não informa cidade.
    /// </summary>
    public string? City { get; }

    /// <summary>
    /// Cria a praça. País vazio, acima do teto, ou cidade acima do teto devolvem
    /// <see cref="AgentsErrors.DossierInvalid"/>.
    /// </summary>
    /// <param name="country">País. Obrigatório.</param>
    /// <param name="city">Cidade. Opcional; só espaços viram ausência.</param>
    /// <returns>A praça normalizada ou falha de contrato.</returns>
    public static Result<DossierMarket> Create(string? country, string? city)
    {
        if (string.IsNullOrWhiteSpace(country))
        {
            return Result<DossierMarket>.Failure(AgentsErrors.DossierInvalid);
        }

        var normalizedCountry = country.Trim();
        if (normalizedCountry.Length > DossierLimits.MaxMarketTextLength)
        {
            return Result<DossierMarket>.Failure(AgentsErrors.DossierInvalid);
        }

        string? normalizedCity = null;
        if (!string.IsNullOrWhiteSpace(city))
        {
            normalizedCity = city.Trim();
            if (normalizedCity.Length > DossierLimits.MaxMarketTextLength)
            {
                return Result<DossierMarket>.Failure(AgentsErrors.DossierInvalid);
            }
        }

        return Result<DossierMarket>.Success(new DossierMarket(normalizedCountry, normalizedCity));
    }

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Country;
        yield return City;
    }
}
