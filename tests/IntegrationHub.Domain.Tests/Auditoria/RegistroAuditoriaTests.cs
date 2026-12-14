using System.Globalization;
using System.Reflection;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Domain.Tests.Auditoria;

public sealed class RegistroAuditoriaTests
{
    // 10:00 em Brasília é 13:00 UTC.
    private static readonly DateTimeOffset AgoraEmBrasilia = new(2026, 12, 11, 10, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void DeveGerarIdVersao7PelaHoraInformada_QuandoRegistrar()
    {
        var registro = Edicao(AgoraEmBrasilia);

        registro.Id.Version.ShouldBe(7);
        long.Parse(registro.Id.ToString("N")[..12], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            .ShouldBe(AgoraEmBrasilia.ToUnixTimeMilliseconds());
    }

    [Fact]
    public void DeveGuardarQuandoEmUtc_QuandoAHoraVierEmOutroFuso()
    {
        var registro = Edicao(AgoraEmBrasilia);

        registro.Quando.Offset.ShouldBe(TimeSpan.Zero);
        registro.Quando.ShouldBe(new DateTimeOffset(2026, 12, 11, 13, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void DeveGuardarCadaCampo_QuandoRegistrar()
    {
        var edicao = Edicao(AgoraEmBrasilia);
        var criacaoComFalha = RegistroAuditoria.Registrar(AcaoAuditoria.Criar, ObjetoAuditoria.Usuario, null, "Sistema (subida)", null,
            "Bruno Lima", "bruno.lima@exemplo.com", ResultadoAuditoria.Falha, [], PerfilUsuario.Administrador, null, AgoraEmBrasilia);

        edicao.Acao.ShouldBe(AcaoAuditoria.Editar);
        edicao.Objeto.ShouldBe(ObjetoAuditoria.Usuario);
        edicao.AutorId.ShouldBe("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f");
        edicao.AutorNome.ShouldBe("Admin Teste");
        edicao.AlvoId.ShouldBe("0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77");
        edicao.AlvoNome.ShouldBe("Ana Teste");
        edicao.AlvoEmail.ShouldBe("ana.teste@exemplo.com");
        edicao.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        edicao.CamposAlterados.ShouldBe(["nome", "email"]);
        edicao.Perfil.ShouldBeNull();
        edicao.TraceId.ShouldBe("0af7651916cd43dd8448eb211c80319c");
        criacaoComFalha.Acao.ShouldBe(AcaoAuditoria.Criar);
        criacaoComFalha.AutorId.ShouldBeNull();
        criacaoComFalha.AutorNome.ShouldBe("Sistema (subida)");
        criacaoComFalha.AlvoId.ShouldBeNull();
        criacaoComFalha.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        criacaoComFalha.CamposAlterados.ShouldBeEmpty();
        criacaoComFalha.Perfil.ShouldBe(PerfilUsuario.Administrador);
        criacaoComFalha.TraceId.ShouldBeNull();
    }

    [Fact]
    public void DeveGuardarUmaCopiaDosCamposAlterados_QuandoAListaMudarDepois()
    {
        List<string> campos = ["nome"];

        var registro = RegistroAuditoria.Registrar(AcaoAuditoria.Editar, ObjetoAuditoria.Usuario, "autor", "Admin Teste", "alvo",
            "Ana Teste", "ana.teste@exemplo.com", ResultadoAuditoria.Sucesso, campos, null, null, AgoraEmBrasilia);
        campos.Add("email");

        registro.CamposAlterados.ShouldBe(["nome"]);
    }

    [Fact]
    public void DeveTerSoOsCamposDaAuditoriaSemMetodoQueAltere_QuandoLerOTipo()
    {
        var tipo = typeof(RegistroAuditoria);

        var propriedades = tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        var metodos = tipo.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(metodo => !metodo.IsSpecialName);

        // Nenhuma senha e nenhum valor de campo: só o que identifica a ação, o autor e o alvo.
        propriedades.Select(propriedade => propriedade.Name).ShouldBe(
        [
            "Quando", "Acao", "Objeto", "AutorId", "AutorNome", "AlvoId", "AlvoNome", "AlvoEmail", "Resultado", "CamposAlterados",
            "Perfil", "TraceId"
        ]);
        propriedades.Where(propriedade => propriedade.SetMethod?.IsPublic == true).ShouldBeEmpty();
        metodos.ShouldBeEmpty();
        tipo.GetConstructors().ShouldBeEmpty();
    }

    [Fact]
    public void DeveTerAsAcoesObjetosEResultadosDaGestaoUsuariosEDoSalesforce_QuandoListarOsValores()
    {
        Enum.GetNames<AcaoAuditoria>().ShouldBe(
            ["Criar", "Editar", "TrocarPerfil", "Desativar", "Reativar", "RedefinirSenha", "Excluir", "Atualizar", "Consultar"]);
        Enum.GetNames<ObjetoAuditoria>().ShouldBe(["Usuario", "Conta", "Contato", "Oportunidade", "Lead", "Caso", "Produto", "PrecoProduto"]);
        Enum.GetNames<ResultadoAuditoria>().ShouldBe(["Sucesso", "Falha"]);
    }

    private static RegistroAuditoria Edicao(DateTimeOffset agora) =>
        RegistroAuditoria.Registrar(AcaoAuditoria.Editar, ObjetoAuditoria.Usuario, "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste",
            "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77", "Ana Teste", "ana.teste@exemplo.com", ResultadoAuditoria.Sucesso, ["nome", "email"],
            null, "0af7651916cd43dd8448eb211c80319c", agora);
}
