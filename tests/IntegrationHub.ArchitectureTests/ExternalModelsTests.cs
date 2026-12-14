using System.Text.RegularExpressions;

namespace IntegrationHub.ArchitectureTests;

// O formato de um sistema externo fica dentro do projeto que fala com ele: o resto do hub só vê os DTOs e o domínio.
public sealed class ExternalModelsTests
{
    [Fact]
    public void DeveSerUsadoSoDentroDoProprioProjeto_QuandoForUmTipoDeExternalModels()
    {
        var pastas = Solucao.PastaSrc.GetDirectories("ExternalModels", SearchOption.AllDirectories)
            .Where(pasta => !Solucao.EstaEmPastaDeBuild(pasta))
            .ToList();

        var violacoes = pastas.SelectMany(pasta =>
        {
            var projeto = pasta.Parent!;
            var uso = new Regex($@"\b{Regex.Escape(projeto.Name)}\.ExternalModels\b");

            return Solucao.ArquivosCsDeSrc()
                .Where(arquivo => !arquivo.FullName.StartsWith(projeto.FullName + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                .Where(arquivo => uso.IsMatch(File.ReadAllText(arquivo.FullName)))
                .Select(arquivo => $"{Solucao.CaminhoRelativo(arquivo)} usa {projeto.Name}.ExternalModels");
        }).ToList();

        pastas.Select(pasta => pasta.Parent!.Name).ShouldContain("IntegrationHub.Identity");
        pastas.Select(pasta => pasta.Parent!.Name).ShouldContain("IntegrationHub.Connectors.Salesforce");
        violacoes.ShouldBeEmpty();
    }
}
