using System.Reflection;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Wolverine.Attributes;

namespace IntegrationHub.ArchitectureTests;

// Os handlers do Wolverine ficam na Application, o assembly que a descoberta do Wolverine inclui. Handler com
// [NonTransactional] fala com sistema externo e grava cada resultado chamando um Request de gravação, que roda na sua
// própria transação; handler com transação só grava e manda para fila.
public sealed class HandlersTests
{
    private const string Aplicacao = "IntegrationHub.Application";
    private static readonly string[] TiposBus = ["IMessageBus", "Wolverine.IMessageBus"];

    [Fact]
    public void DeveSerClasseSealedComUmMetodoHandle_QuandoForUmHandler()
    {
        var handlers = Handlers();

        var foraDaRegra = handlers
            .Where(handler => !handler.IsSealed || handler.IsAbstract || MetodosHandle(handler).Count != 1)
            .Select(handler => handler.FullName)
            .ToList();

        handlers.Select(handler => handler.Name).ShouldContain("ListarUsuariosHandler");
        handlers.Select(handler => handler.Name).ShouldContain("RegistrarAuditoriaHandler");
        foraDaRegra.ShouldBeEmpty();
    }

    [Fact]
    public void DeveTerNonTransactional_QuandoOHandlerReceberUmPort()
    {
        var comPort = Handlers().Where(RecebePort).ToList();

        var semAMarca = comPort.Where(handler => !TemNonTransactional(handler)).Select(handler => handler.FullName).ToList();

        comPort.Select(handler => handler.Name).ShouldContain("ObterUsuarioHandler");
        comPort.Select(handler => handler.Name).ShouldContain("ListarLeadsHandler");
        semAMarca.ShouldBeEmpty();
    }

    [Fact]
    public void DeveNaoChamarSendAsync_QuandoOHandlerTiverNonTransactional()
    {
        var semTransacao = Handlers().Where(TemNonTransactional).ToList();

        var violacoes = semTransacao
            .Where(handler => ChamadasAoBus(handler).Contains("SendAsync"))
            .Select(handler => handler.FullName)
            .ToList();

        semTransacao.Select(handler => handler.Name).ShouldContain("ListarUsuariosHandler");
        semTransacao.Select(handler => handler.Name).ShouldContain("ListarLeadsHandler");
        violacoes.ShouldBeEmpty();
    }

    [Fact]
    public void DeveNaoChamarInvokeAsync_QuandoOHandlerNaoTiverNonTransactional()
    {
        var comTransacao = Handlers().Where(handler => !TemNonTransactional(handler)).ToList();

        var violacoes = comTransacao
            .Where(handler => ChamadasAoBus(handler).Contains("InvokeAsync"))
            .Select(handler => handler.FullName)
            .ToList();

        comTransacao.Select(handler => handler.Name).ShouldContain("RegistrarAuditoriaHandler");
        violacoes.ShouldBeEmpty();
    }

    [Fact]
    public void DeveAcharSoAsChamadasAoBus_QuandoLerOCodigoDeUmHandler()
    {
        const string codigo = """
            namespace Exemplo;

            public sealed class AcaoExemploHandler(IMessageBus bus, Wolverine.IMessageBus outroBus, HttpClient http)
            {
                private readonly IMessageBus _bus = bus;

                public async Task Handle(AcaoExemploRequest request, CancellationToken cancellationToken)
                {
                    await bus.InvokeAsync(new GravarRequest(), cancellationToken);
                    await outroBus.InvokeAsync<RespostaDto>(new LerRequest(), cancellationToken);
                    await this._bus.SendAsync(new AcaoCommand());
                    await http.SendAsync(new HttpRequestMessage(), cancellationToken);
                }
            }
            """;

        var chamadas = ChamadasAoBus(codigo, "AcaoExemploHandler");

        chamadas.ShouldBe(["InvokeAsync", "InvokeAsync", "SendAsync"]);
    }

    private static List<Type> Handlers() =>
        Assembly.Load(Aplicacao).GetTypes()
            .Where(tipo => tipo is { IsClass: true, IsNested: false } && tipo.Name.EndsWith("Handler", StringComparison.Ordinal))
            .ToList();

    private static List<MethodInfo> MetodosHandle(Type handler) =>
        handler.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(metodo => metodo.Name == "Handle")
            .ToList();

    // O port chega pelo construtor ou, pela injeção do Wolverine, como parâmetro do Handle.
    private static bool RecebePort(Type handler) =>
        handler.GetConstructors().SelectMany(construtor => construtor.GetParameters())
            .Concat(MetodosHandle(handler).SelectMany(metodo => metodo.GetParameters()))
            .Any(parametro => parametro.ParameterType is { IsInterface: true } tipo
                && tipo.Name.StartsWith('I') && tipo.Name.EndsWith("Port", StringComparison.Ordinal));

    private static bool TemNonTransactional(Type handler) =>
        handler.IsDefined(typeof(NonTransactionalAttribute), inherit: false)
        || MetodosHandle(handler).Any(metodo => metodo.IsDefined(typeof(NonTransactionalAttribute), inherit: false));

    // Um tipo por arquivo, com o nome do arquivo: o código do handler está no <Nome>.cs da Application.
    private static List<string> ChamadasAoBus(Type handler)
    {
        var arquivo = Solucao.ArquivosCsDeSrc()
            .Single(arquivo => arquivo.Name == $"{handler.Name}.cs"
                && arquivo.FullName.Contains($"{Path.DirectorySeparatorChar}{Aplicacao}{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

        return ChamadasAoBus(File.ReadAllText(arquivo.FullName), handler.Name);
    }

    // Métodos chamados sobre um parâmetro, campo ou variável declarado como IMessageBus.
    private static List<string> ChamadasAoBus(string codigo, string nomeClasse)
    {
        var classe = CSharpSyntaxTree.ParseText(codigo).GetCompilationUnitRoot()
            .DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .Single(classe => classe.Identifier.Text == nomeClasse);
        var nomesBus = classe.DescendantNodes().OfType<ParameterSyntax>()
            .Where(parametro => EhBus(parametro.Type))
            .Select(parametro => parametro.Identifier.Text)
            .Concat(classe.DescendantNodes().OfType<VariableDeclarationSyntax>()
                .Where(declaracao => EhBus(declaracao.Type))
                .SelectMany(declaracao => declaracao.Variables.Select(variavel => variavel.Identifier.Text)))
            .ToHashSet(StringComparer.Ordinal);

        return classe.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Select(chamada => chamada.Expression)
            .OfType<MemberAccessExpressionSyntax>()
            .Where(acesso => NomeReceptor(acesso.Expression) is { } nome && nomesBus.Contains(nome))
            .Select(acesso => acesso.Name.Identifier.Text)
            .ToList();
    }

    private static bool EhBus(TypeSyntax? tipo) => tipo is not null && TiposBus.Contains(tipo.ToString());

    private static string? NomeReceptor(ExpressionSyntax receptor) => receptor switch
    {
        IdentifierNameSyntax nome => nome.Identifier.Text,
        MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } membro => membro.Name.Identifier.Text,
        _ => null
    };
}
