using Agents.Domain;
using BuildingBlocks.Domain.Abstractions;
using BuildingBlocks.Domain.Primitives;

namespace Agents.Domain.Dossiers;

/// <summary>
/// Restrições extras do briefing: termos proibidos, concorrentes e promessas que não podem ser feitas.
/// </summary>
public sealed class DossierRestrictions : ValueObject
{
    private readonly List<string> _forbiddenTerms;
    private readonly List<string> _competitors;
    private readonly List<string> _disallowedClaims;

    /// <summary>
    /// Construtor vazio. As listas começam vazias e são preenchidas em seguida.
    /// </summary>
    private DossierRestrictions()
    {
        _forbiddenTerms = [];
        _competitors = [];
        _disallowedClaims = [];
    }

    private DossierRestrictions(
        IReadOnlyList<string> forbiddenTerms,
        IReadOnlyList<string> competitors,
        IReadOnlyList<string> disallowedClaims)
    {
        _forbiddenTerms = [.. forbiddenTerms];
        _competitors = [.. competitors];
        _disallowedClaims = [.. disallowedClaims];
    }

    /// <summary>
    /// Obtém os termos proibidos extras, além do Brand Voice.
    /// </summary>
    public IReadOnlyList<string> ForbiddenTerms => _forbiddenTerms;

    /// <summary>
    /// Obtém os concorrentes que o briefing nomeia.
    /// </summary>
    public IReadOnlyList<string> Competitors => _competitors;

    /// <summary>
    /// Obtém as promessas que não podem ser feitas.
    /// </summary>
    public IReadOnlyList<string> DisallowedClaims => _disallowedClaims;

    /// <summary>
    /// Cria as três listas. <c>null</c> vira lista vazia. Item vazio, duplicata, item acima do teto
    /// ou lista acima do teto devolvem <see cref="AgentsErrors.DossierInvalid"/>.
    /// </summary>
    /// <param name="forbiddenTerms">Termos proibidos extras.</param>
    /// <param name="competitors">Concorrentes.</param>
    /// <param name="disallowedClaims">Promessas que não podem ser feitas.</param>
    /// <returns>As listas normalizadas ou falha de contrato.</returns>
    public static Result<DossierRestrictions> Create(
        IReadOnlyList<string>? forbiddenTerms,
        IReadOnlyList<string>? competitors,
        IReadOnlyList<string>? disallowedClaims)
    {
        var terms = Normalize(forbiddenTerms);
        if (terms.IsFailure)
        {
            return Result<DossierRestrictions>.Failure(terms.Error);
        }

        var names = Normalize(competitors);
        if (names.IsFailure)
        {
            return Result<DossierRestrictions>.Failure(names.Error);
        }

        var claims = Normalize(disallowedClaims);
        if (claims.IsFailure)
        {
            return Result<DossierRestrictions>.Failure(claims.Error);
        }

        return Result<DossierRestrictions>.Success(new DossierRestrictions(terms.Value, names.Value, claims.Value));
    }

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return "terms";
        foreach (var term in ForbiddenTerms)
        {
            yield return term;
        }

        yield return "competitors";
        foreach (var competitor in Competitors)
        {
            yield return competitor;
        }

        yield return "claims";
        foreach (var claim in DisallowedClaims)
        {
            yield return claim;
        }
    }

    private static Result<IReadOnlyList<string>> Normalize(IReadOnlyList<string>? items)
    {
        if (items is null)
        {
            return Result<IReadOnlyList<string>>.Success([]);
        }

        if (items.Count > DossierLimits.MaxRestrictionItems)
        {
            return Result<IReadOnlyList<string>>.Failure(AgentsErrors.DossierInvalid);
        }

        var normalized = new List<string>(items.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item))
            {
                return Result<IReadOnlyList<string>>.Failure(AgentsErrors.DossierInvalid);
            }

            var trimmed = item.Trim();
            if (trimmed.Length > DossierLimits.MaxRestrictionItemLength || !seen.Add(trimmed))
            {
                return Result<IReadOnlyList<string>>.Failure(AgentsErrors.DossierInvalid);
            }

            normalized.Add(trimmed);
        }

        return Result<IReadOnlyList<string>>.Success(normalized);
    }
}
