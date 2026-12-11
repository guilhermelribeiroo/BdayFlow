namespace BdayFlow.Application.Common;

/// <summary>
/// Mensagens de validação compartilhadas por validators e pelos exemplos do OpenAPI,
/// para que o contrato publicado não divirja das respostas reais.
/// </summary>
public static class MensagensDeValidacao
{
    public const string PaginaForaDoIntervalo = "A página deve estar entre 1 e 1.000.000.";
    public const string TamanhoPaginaForaDoIntervalo = "O tamanho da página deve estar entre 1 e 100.";
}
