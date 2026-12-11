using IntegrationHub.Persistence.Context;

namespace IntegrationHub.IntegrationTests.Api.Exemplos;

// Handler com transação: só adiciona a linha, sem SaveChanges; quem grava é o Wolverine ao terminar.
public sealed class GravarLinhaExemploHandler(IntegrationHubDbContext contexto)
{
    public const string MensagemFalha = "Falha depois de adicionar a linha.";

    public void Handle(GravarLinhaExemploRequest request)
    {
        contexto.Add(new LinhaExemplo { Id = request.Id });

        if (request.Lancar)
            throw new InvalidOperationException(MensagemFalha);
    }
}
