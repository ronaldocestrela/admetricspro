using BuildingBlocks.Domain.Tenants;

namespace Tenants.Application.Rbac.Attributes;

/// <summary>
/// Atributo decorador para comandos e consultas que requerem permissões operacionais granulares do inquilino.
/// Especializa o atributo de BuildingBlocks para os call sites já existentes deste módulo.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
public sealed class RequireTenantPermissionAttribute : BuildingBlocks.Application.Security.RequireTenantPermissionAttribute
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="RequireTenantPermissionAttribute"/>.
    /// </summary>
    /// <param name="permission">Permissão requerida para executar a requisição.</param>
    public RequireTenantPermissionAttribute(TenantPermission permission)
        : base(permission)
    {
    }
}
