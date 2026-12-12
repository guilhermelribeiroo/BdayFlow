using System.Globalization;
using BdayFlow.Application.Enderecos;
using BdayFlow.Application.Notificacoes;
using BdayFlow.Application.Usuarios;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace BdayFlow.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Mensagens padrão do FluentValidation em português do Brasil.
        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("pt-BR");

        RegistrarValidators(services);

        services.AddScoped<UsuarioService>();
        services.AddScoped<NotificacaoService>();
        services.AddScoped<CepService>();

        return services;
    }

    /// <summary>
    /// Registra todo <c>IValidator&lt;T&gt;</c> concreto da assembly (inclusive os internos).
    /// </summary>
    private static void RegistrarValidators(IServiceCollection services)
    {
        var validators = typeof(DependencyInjection).Assembly
            .GetTypes()
            .Where(tipo => tipo is { IsAbstract: false, IsInterface: false });

        foreach (var tipo in validators)
        {
            var contratos = tipo.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValidator<>));

            foreach (var contrato in contratos)
                services.AddScoped(contrato, tipo);
        }
    }
}
