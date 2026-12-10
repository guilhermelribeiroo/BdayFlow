namespace BdayFlow.Worker.Servicos;

internal interface IRetryDelayPolicy
{
    TimeSpan GetDelay(int tentativa);
}
