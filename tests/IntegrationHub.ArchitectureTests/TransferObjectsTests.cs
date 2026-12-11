using System.Runtime.CompilerServices;

namespace IntegrationHub.ArchitectureTests;

public sealed class TransferObjectsTests
{
    [Fact]
    public void DeveSerRecordTerminadoEmDto_QuandoForUmTipoDeTransferObjects()
    {
        var tipos = Solucao.AssembliesDeSrc()
            .SelectMany(assembly => assembly.GetTypes())
            .Where(tipo => tipo.Namespace?.Split('.').Contains("TransferObjects") == true && !tipo.IsDefined(typeof(CompilerGeneratedAttribute), false))
            .ToList();

        var foraDaRegra = tipos
            .Where(tipo => !tipo.Name.EndsWith("Dto", StringComparison.Ordinal) || !EhRecord(tipo))
            .Select(tipo => tipo.FullName)
            .ToList();

        tipos.Select(tipo => tipo.FullName).ShouldContain("IntegrationHub.Application.TransferObjects.Usuarios.UsuarioDto");
        foraDaRegra.ShouldBeEmpty();
    }

    // O compilador gera o método <Clone>$ só nos records.
    private static bool EhRecord(Type tipo) => tipo.GetMethod("<Clone>$") is not null;
}
