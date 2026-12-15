# Domínio

O IntegrationHub não é dono das contas, contatos e oportunidades: eles vivem no Salesforce. Os usuários também não são
dele: vivem no Keycloak. O que é dele:

| Entidade | Tabela | O que é | Quem grava |
|---|---|---|---|
| `RegistroAuditoria` | `registros_auditoria` | Uma ação feita no hub (hoje, na gestão de usuários), com quem fez, quando, o alvo e o resultado | Só o `RegistrarAuditoriaRequest` ([seção 9](#9-usuários-e-auditoria)) |
| `Conta`, `Contato`, `Oportunidade` | `contas`, `contatos`, `oportunidades` | **Cópia local** dos registros do Salesforce, lida pela API | Só o sincronismo |
| `ExecucaoSincronizacao` | `execucoes_sincronizacao` | Uma execução do sincronismo de um objeto, com os totais | Início, gravação de cada página e conclusão |
| `AtualizacaoEmLote` | `atualizacoes_em_lote` (+ `atualizacoes_em_lote_falhas`) | Um lote de atualizações enviado ao Salesforce (sObject Collections ou Bulk API 2.0) | Pedido na API, envio e acompanhamento |
| `Exportacao` | `exportacoes` | Um arquivo CSV gerado a partir da cópia local, para download | Pedido na API, geração e expiração |

Hoje existe só o `RegistroAuditoria`; as cópias locais, as execuções, os lotes e as exportações chegam nas Fases 3 e 4,
com o desenho das seções 1 a 5. Não há eventos de domínio. Leads, casos e produtos/preços **não** têm cópia local: são
consultados na hora ([seção 6](#6-consultas-na-hora)).

## 1. Cópias locais: Conta, Contato e Oportunidade

A cópia local é **somente leitura** para a API. Ninguém altera uma conta direto no nosso banco:
- mudanças vão para o Salesforce por **atualização imediata** ou **em lote** ([seção 4](#4-atualizações));
- a cópia reflete a mudança no **próximo sincronismo** (no máximo 15 minutos depois, ou na hora, se alguém disparar).

### Campos

Todas têm o `Id` local (Guid v7) e os campos de controle:

| Campo de controle | Campo no Salesforce | Para quê |
|---|---|---|
| `IdCrm` | `Id` (18 caracteres) | Identificador usado pela API; único na tabela |
| `ModificadoNoCrmEm` | `SystemModstamp` | Decide se o registro mudou e serve de marca d'água do sincronismo |
| `ExcluidoNoCrm` | `IsDeleted` | Registro foi para a lixeira do Salesforce (ou sumiu, na sincronização completa) |
| `SincronizadoEm` | — | Quando o hub gravou o registro pela última vez |

Os nomes dos campos de controle são iguais nas três entidades (referem-se ao registro).

| Entidade (objeto) | Campos de negócio (campo no Salesforce) |
|---|---|
| `Conta` (`Account`) | `Nome` (Name), `NumeroConta` (AccountNumber), `Tipo` (Type), `Setor` (Industry), `Telefone` (Phone), `Site` (Website), `Cidade` (BillingCity), `Estado` (BillingState), `Pais` (BillingCountry) |
| `Contato` (`Contact`) | `ContaIdCrm` (AccountId), `Nome` (FirstName), `Sobrenome` (LastName), `Email`, `Telefone` (Phone), `Cargo` (Title) |
| `Oportunidade` (`Opportunity`) | `ContaIdCrm` (AccountId), `Nome` (Name), `Etapa` (StageName), `Valor` (Amount), `DataFechamento` (CloseDate), `Probabilidade` (Probability), `Fechada` (IsClosed), `Ganha` (IsWon) |

- **Lista inicial:** os campos são uma proposta para a v1 e são confirmados com o negócio
  ([ROADMAP.md](ROADMAP.md#decisões-em-aberto)). O passo a passo para acrescentar um campo está no
  [GUIA-DE-IMPLEMENTACAO.md](GUIA-DE-IMPLEMENTACAO.md#5-novo-campo-num-objeto-sincronizado) e termina sempre com uma
  **sincronização completa**.
- **Sem campos de fórmula que dependem de outro objeto:** quando um registro relacionado muda, o `SystemModstamp` do
  registro com a fórmula pode não mudar, e o sincronismo não percebe ([seção 2](#limites-conhecidos)).
- **Sem chave estrangeira entre as cópias:** um contato pode chegar antes da conta dele (os objetos sincronizam em
  paralelo). `ContaIdCrm` é só uma coluna indexada, e a ligação é feita na consulta.
- **Picklists** (`Tipo`, `Setor`, `Etapa`) ficam como texto, no valor da API do Salesforce.

### Código

O conector entrega cada registro lido como um `Dados<Objeto>`, um record do domínio:

```csharp
namespace IntegrationHub.Domain.Contas;

public sealed record DadosConta(
    string IdCrm,
    string Nome,
    string? NumeroConta,
    string? Tipo,
    string? Setor,
    string? Telefone,
    string? Site,
    string? Cidade,
    string? Estado,
    string? Pais,
    DateTimeOffset ModificadoNoCrmEm,
    bool ExcluidoNoCrm);
```

```csharp
namespace IntegrationHub.Domain.Contas;

public sealed class Conta : Entity
{
    private Conta() { }

    public string IdCrm { get; private set; } = string.Empty;
    public string Nome { get; private set; } = string.Empty;
    public string? NumeroConta { get; private set; }
    public string? Tipo { get; private set; }
    public string? Setor { get; private set; }
    public string? Telefone { get; private set; }
    public string? Site { get; private set; }
    public string? Cidade { get; private set; }
    public string? Estado { get; private set; }
    public string? Pais { get; private set; }
    public DateTimeOffset ModificadoNoCrmEm { get; private set; }
    public bool ExcluidoNoCrm { get; private set; }
    public DateTimeOffset SincronizadoEm { get; private set; }

    public static Conta Criar(DadosConta dados, DateTimeOffset agora)
    {
        var conta = new Conta { Id = Guid.CreateVersion7(agora), IdCrm = dados.IdCrm };
        conta.Copiar(dados, agora);
        return conta;
    }

    public ResultadoRegistroSincronizado AplicarDoCrm(DadosConta dados, bool regravarIguais, DateTimeOffset agora)
    {
        var maisAntigo = dados.ModificadoNoCrmEm < ModificadoNoCrmEm;
        var igual = dados.ModificadoNoCrmEm == ModificadoNoCrmEm;

        if (maisAntigo || (igual && !regravarIguais))
            return ResultadoRegistroSincronizado.Ignorado;

        Copiar(dados, agora);

        return dados.ExcluidoNoCrm ? ResultadoRegistroSincronizado.Excluido : ResultadoRegistroSincronizado.Atualizado;
    }

    private void Copiar(DadosConta dados, DateTimeOffset agora)
    {
        Nome = dados.Nome;
        NumeroConta = dados.NumeroConta;
        Tipo = dados.Tipo;
        Setor = dados.Setor;
        Telefone = dados.Telefone;
        Site = dados.Site;
        Cidade = dados.Cidade;
        Estado = dados.Estado;
        Pais = dados.Pais;
        ModificadoNoCrmEm = dados.ModificadoNoCrmEm;
        ExcluidoNoCrm = dados.ExcluidoNoCrm;
        SincronizadoEm = agora;
    }
}
```

`Contato` e `Oportunidade` seguem exatamente o mesmo formato, cada um com o seu `Dados<Objeto>`. Não há classe base
comum: cada entidade é curta e lida sozinha.

## 2. Sincronismo

**Objetivo:** manter a cópia local igual ao Salesforce trazendo **só o que mudou** desde a última vez
([ADR-0020](adr/0020-sincronismo-incremental-por-systemmodstamp.md)).

### Os dois modos

| Modo | Gatilho | Lê | Registro igual | Ao terminar |
|---|---|---|---|---|
| **Incremental** (padrão) | `POST /api/v1/<objeto>/sincronizacoes` ou `SincronizarCrmJob` a cada 15 min | Só o que mudou desde a marca d'água | Ignora | Conclui |
| **Completa** | `POST /api/v1/<objeto>/sincronizacoes?completa=true` (só manual) | O objeto inteiro | Regrava | Marca como excluído o que existe na cópia e não veio do Salesforce, e conclui |

A sincronização completa serve para:
- **preencher um campo novo** (os registros que não mudaram no Salesforce nunca voltariam na incremental);
- **reconciliar exclusões** que a incremental não vê (registro que saiu da lixeira ou foi excluído em definitivo).

Ela custa 1 chamada à API a cada 2.000 registros do objeto, por isso é manual.

### Como funciona

```
1. Gatilho cria a ExecucaoSincronizacao (EmAndamento) e envia Sincronizar<Objetos>Command para a fila   ← mesmo commit
2. Sincronizar<Objetos>Handler (Jobs, [NonTransactional]):
     incremental: desde = maior ModificadoNoCrmEm da cópia − margem de segurança (5 min)
     completa:    desde = nenhum (lê tudo)
     repete:
        lê no Salesforce até 2.000 registros a partir da posição atual (queryAll, inclui excluídos)
        grava a página (Gravar<Objetos>SincronizadasRequest, transação própria)
        posição = (SystemModstamp, Id) do último registro da página
     até vir uma página incompleta
3. Concluir<...>Request (transação própria): na completa, marca os não vistos como excluídos; conclui a execução
```

**O que a gravação faz com cada registro lido:**

| Situação | Resultado | O que acontece |
|---|---|---|
| Não existe na cópia e não está excluído | `Inserido` | `Conta.Criar` |
| Não existe na cópia e já está excluído | `Ignorado` | Nada: nunca foi visto e não interessa mais |
| Existe e o `SystemModstamp` lido é **mais novo** | `Atualizado` | Copia os campos; `SincronizadoEm = agora` |
| Existe, é mais novo e está **excluído** | `Excluido` | Marca `ExcluidoNoCrm = true` |
| Existe e o `SystemModstamp` é **igual** | `Ignorado` (incremental) ou `Atualizado` (completa) | Na completa, regrava (preenche campo novo) |
| Existe e o `SystemModstamp` é **mais antigo** | `Ignorado` | Nada |
| Existe marcado como excluído e voltou da lixeira | `Atualizado` | `ExcluidoNoCrm = false` e campos atualizados |

**Handler de gravação** (uma página por transação):

```csharp
namespace IntegrationHub.Application.Commands.Contas.GravarContasSincronizadas;

public sealed class GravarContasSincronizadasHandler(
    IContaRepository contas,
    IExecucaoSincronizacaoRepository execucoes,
    TimeProvider relogio)
{
    public async Task Handle(GravarContasSincronizadasRequest request, CancellationToken cancellationToken)
    {
        var agora = relogio.GetUtcNow();
        var execucao = await execucoes.ObterPorIdAsync(request.ExecucaoId, cancellationToken)
            ?? throw new NotFoundException("sincronizacoes.sincronizacao_nao_encontrada", "Sincronização não encontrada.");
        var existentes = await contas.ObterPorIdsCrmAsync(request.Contas.Select(c => c.IdCrm).ToList(), cancellationToken);

        var resultados = request.Contas.Select(dados => Gravar(dados, existentes, execucao.Completa, agora)).ToList();

        execucao.RegistrarPagina(resultados, agora);
    }

    private ResultadoRegistroSincronizado Gravar(
        DadosConta dados, IReadOnlyDictionary<string, Conta> existentes, bool completa, DateTimeOffset agora)
    {
        if (existentes.TryGetValue(dados.IdCrm, out var conta))
            return conta.AplicarDoCrm(dados, regravarIguais: completa, agora);

        if (dados.ExcluidoNoCrm)
            return ResultadoRegistroSincronizado.Ignorado;

        contas.Adicionar(Conta.Criar(dados, agora));
        return ResultadoRegistroSincronizado.Inserido;
    }
}
```

**Handler de conclusão:**

```csharp
namespace IntegrationHub.Application.Commands.Contas.ConcluirSincronizacaoDeContas;

public sealed class ConcluirSincronizacaoDeContasHandler(
    IContaRepository contas,
    IExecucaoSincronizacaoRepository execucoes,
    TimeProvider relogio)
{
    public async Task Handle(ConcluirSincronizacaoDeContasRequest request, CancellationToken cancellationToken)
    {
        var execucao = await execucoes.ObterPorIdAsync(request.ExecucaoId, cancellationToken)
            ?? throw new NotFoundException("sincronizacoes.sincronizacao_nao_encontrada", "Sincronização não encontrada.");

        // Na completa, todo registro lido teve SincronizadoEm atualizado; o que ficou para trás não existe mais no CRM.
        var naoEncontradas = execucao.Completa
            ? await contas.MarcarNaoSincronizadasComoExcluidasAsync(execucao.IniciadaEm, cancellationToken)
            : 0;

        execucao.Concluir(naoEncontradas, relogio.GetUtcNow());
    }
}
```

- **Por que a conclusão é um passo separado:** a marcação dos não vistos é um `ExecuteUpdate` direto no banco. Feita na
  mesma transação da última página, ela atingiria registros daquela página que ainda não foram salvos.
- **O handler de leitura** está em [CONVENCOES-CODIGO.md](CONVENCOES-CODIGO.md#7-application).

### Por que funciona sem perder nada

| Cuidado | Como |
|---|---|
| **Marca d'água no próprio dado** | É o maior `ModificadoNoCrmEm` já gravado, e não a hora do nosso relógio. Só datas do Salesforce são comparadas entre si |
| **Margem de segurança** | A leitura começa 5 min antes da marca d'água. Cobre gravações que o Salesforce confirma com atraso e a precisão de segundos do SOQL. O que já está na cópia é `Ignorado` |
| **Paginação por chave** | Cada página começa depois do `(SystemModstamp, Id)` do último registro lido. Funciona mesmo quando milhares de registros têm o mesmo `SystemModstamp` (comum em carga em massa) e não depende de cursor |
| **Página gravada é página salva** | Cada página tem a sua transação. Se o processo cair no meio, a próxima tentativa recalcula a marca d'água e continua de onde parou |
| **Repetir não estraga** | Ler o mesmo registro duas vezes dá `Ignorado` |

### ExecucaoSincronizacao

| Campo | Tipo | Exemplo |
|---|---|---|
| `Id` | `Guid` (v7) | |
| `Objeto` | `ObjetoCrm` | `Conta` |
| `Gatilho` | `GatilhoSincronizacao` | `Manual`, `Agendado` |
| `Completa` | `bool` | `true` na sincronização completa |
| `Status` | `StatusSincronizacao` | `EmAndamento`, `Concluida`, `Falhou` |
| `Lidos`, `Inseridos`, `Atualizados`, `Ignorados`, `Excluidos` | `int` | Somados a cada página; `Excluidos` inclui os não vistos da completa |
| `Erro` | `string?` | Motivo da falha |
| `IniciadaEm`, `AtualizadaEm`, `FinalizadaEm` | `DateTimeOffset` | UTC; `AtualizadaEm` muda a cada página |

```
Iniciar() ─► EmAndamento ──RegistrarPagina()──► EmAndamento
                  │
                  ├──Concluir(naoEncontradas)──► Concluida
                  └──Falhar(motivo)──► Falhou
```

```csharp
namespace IntegrationHub.Domain.Sincronizacoes;

public sealed class ExecucaoSincronizacao : Entity
{
    private ExecucaoSincronizacao() { }

    public ObjetoCrm Objeto { get; private set; }
    public GatilhoSincronizacao Gatilho { get; private set; }
    public bool Completa { get; private set; }
    public StatusSincronizacao Status { get; private set; }
    public int Lidos { get; private set; }
    public int Inseridos { get; private set; }
    public int Atualizados { get; private set; }
    public int Ignorados { get; private set; }
    public int Excluidos { get; private set; }
    public string? Erro { get; private set; }
    public DateTimeOffset IniciadaEm { get; private set; }
    public DateTimeOffset AtualizadaEm { get; private set; }
    public DateTimeOffset? FinalizadaEm { get; private set; }

    public static ExecucaoSincronizacao Iniciar(
        ObjetoCrm objeto, GatilhoSincronizacao gatilho, bool completa, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(agora),
        Objeto = objeto,
        Gatilho = gatilho,
        Completa = completa,
        Status = StatusSincronizacao.EmAndamento,
        IniciadaEm = agora,
        AtualizadaEm = agora
    };

    public void RegistrarPagina(IReadOnlyCollection<ResultadoRegistroSincronizado> resultados, DateTimeOffset agora)
    {
        CheckRule(new SomenteSincronizacaoEmAndamentoPodeMudarRule(Status));

        Lidos += resultados.Count;
        Inseridos += resultados.Count(r => r == ResultadoRegistroSincronizado.Inserido);
        Atualizados += resultados.Count(r => r == ResultadoRegistroSincronizado.Atualizado);
        Ignorados += resultados.Count(r => r == ResultadoRegistroSincronizado.Ignorado);
        Excluidos += resultados.Count(r => r == ResultadoRegistroSincronizado.Excluido);
        AtualizadaEm = agora;
    }

    public void Concluir(int excluidosPorNaoEncontrados, DateTimeOffset agora)
    {
        CheckRule(new SomenteSincronizacaoEmAndamentoPodeMudarRule(Status));

        Excluidos += excluidosPorNaoEncontrados;
        Status = StatusSincronizacao.Concluida;
        AtualizadaEm = agora;
        FinalizadaEm = agora;
    }

    public void Falhar(string motivo, DateTimeOffset agora)
    {
        CheckRule(new SomenteSincronizacaoEmAndamentoPodeMudarRule(Status));

        Status = StatusSincronizacao.Falhou;
        Erro = motivo;
        AtualizadaEm = agora;
        FinalizadaEm = agora;
    }

    public bool EstaSemProgresso(DateTimeOffset agora, TimeSpan limite) =>
        Status == StatusSincronizacao.EmAndamento && agora - AtualizadaEm > limite;
}
```

### Uma execução por objeto

- **Ao iniciar,** o hub procura uma execução `EmAndamento` do mesmo objeto:
  - **não existe:** cria a nova;
  - **existe e está progredindo:** o pedido manual recebe **409** `sincronizacoes.sincronizacao_em_andamento`; o
    agendado pula o objeto;
  - **existe, mas está sem progresso** há mais de `TempoMaximoSemProgresso` (30 min): ela é marcada `Falhou`
    ("Interrompida sem progresso.") e a nova é criada.
- **Execução sem progresso** acontece quando a mensagem esgotou as tentativas e foi para a DLQ (por exemplo, Salesforce
  fora do ar por muito tempo). A execução seguinte retoma pela marca d'água, sem perder nada.
- **Mensagem antiga:** o handler de leitura confere se a execução ainda está `EmAndamento` antes de começar. Uma
  tentativa atrasada de uma execução já encerrada é ignorada.
- **Na fila:** cada objeto tem a sua fila, processada uma mensagem por vez em todo o cluster
  ([FILAS.md](FILAS.md#2-filas)). Contas, contatos e oportunidades sincronizam em paralelo entre si.

### Regras

| Regra | Código | HTTP |
|---|---|---|
| `SomenteSincronizacaoEmAndamentoPodeMudarRule` | `sincronizacoes.alteracao_nao_permitida` | 422 (só ocorre internamente) |
| Já existe execução em andamento do objeto | `sincronizacoes.sincronizacao_em_andamento` | 409 |
| Execução não encontrada | `sincronizacoes.sincronizacao_nao_encontrada` | 404 |

### Limites conhecidos

Todos confirmados na documentação oficial do Salesforce ([REFERENCIAS.md](REFERENCIAS.md#salesforce)):

- **Exclusões na incremental:** o `queryAll` só traz excluídos enquanto estão na lixeira (até 15 dias, ou menos se a
  lixeira for esvaziada). Exclusões definitivas (*hard delete*) nunca aparecem. A **sincronização completa** cobre os dois
  casos; rode-a se o sincronismo ficar parado por dias.
- **Mesclagem (merge):** os registros perdedores de uma mesclagem chegam como excluídos e ficam marcados.
- **Mudança sem `SystemModstamp`:** campos de fórmula que dependem de outro objeto podem mudar sem alterar o
  `SystemModstamp` do registro. Não sincronize esse tipo de campo.
- **Precisão:** os formatos de data e hora documentados do SOQL vão até os segundos; a margem de 5 minutos cobre
  empates em frações de segundo.
- **Carga inicial:** a primeira execução lê o objeto inteiro, em páginas de 2.000 (uma chamada à API por página). Para
  objetos muito grandes, o caminho é o Bulk API 2.0 Query, sem mudar o port.

## 3. Consulta das cópias locais

| Endpoint | Fonte |
|---|---|
| `GET /api/v1/contas`, `/contatos`, `/oportunidades` | Tabela local, com filtros e paginação |
| `GET /api/v1/contas/{idCrm}` (e equivalentes) | Tabela local, pelo `IdCrm` |

- **Excluídos no CRM:** ficam fora das listagens, a menos que o filtro `incluirExcluidos=true` seja usado. A consulta por
  `{idCrm}` devolve o registro com `excluidoNoCrm: true`.
- **Atualidade:** todo DTO traz `modificadoNoCrmEm` e `sincronizadoEm`, para o cliente saber de quando é o dado.
- **Não encontrado:** 404 `contas.conta_nao_encontrada`, `contatos.contato_nao_encontrado` ou
  `oportunidades.oportunidade_nao_encontrada`.
- **Sem chamada ao Salesforce:** a consulta local não gasta cota de API e responde mesmo com o Salesforce fora do ar.

## 4. Atualizações

Toda alteração vai para o **Salesforce**; a cópia local só muda pelo sincronismo
([ADR-0021](adr/0021-atualizacoes-rest-e-bulk.md)). Cada caminho tem o seu endpoint, e quem chama escolhe. A
recomendação oficial do Salesforce é usar chamadas REST agrupadas para volumes pequenos e o Bulk API 2.0 acima de 2.000
registros.

| Caminho | Endpoint | Como chega ao Salesforce | Resposta | Custo de API |
|---|---|---|---|---|
| **Imediata** (um registro, desde a Fase 2) | `PATCH /api/v1/<objeto>/{idCrm}` | REST `PATCH /sobjects/<Objeto>/{id}`, na hora | 204, 404, 422 ou 503 | 1 chamada |
| **Lote** (até 2.000) | `POST /api/v1/<objeto>/atualizacoes-em-lote` | Fila → **sObject Collections**, até 200 registros por chamada | 202 + acompanhamento; resultado em segundos | 1 chamada a cada 200 |
| **Em massa** (até 10.000) | `POST /api/v1/<objeto>/atualizacoes-em-massa` | Fila → **Bulk API 2.0** (job, CSV, acompanhamento) | 202 + acompanhamento; resultado em minutos | ~5 a 10 chamadas por lote |

- **Limites por via:** `MaximoDeRegistrosCollections` (2.000) e `MaximoDeRegistrosBulk` (10.000); acima do limite da
  via, 400.
- **Mesma entidade:** as duas vias criam uma `AtualizacaoEmLote`, com a `Via` gravada, acompanhada pelo mesmo endpoint.

### Campos que podem ser atualizados

Cada objeto tem um DTO `Campos<Objeto>Dto` com **só os campos permitidos**: é o corpo do `PATCH` e, na Fase 4, os
campos de cada registro do lote. Campo `null` não é alterado.

| Objeto | DTO | Campos (no Salesforce) |
|---|---|---|
| Conta | `CamposContaDto` | `Nome` (`Name`, 255), `Telefone` (`Phone`, 40), `Site` (`Website`, 255), `Setor` (`Industry`, 255) |
| Contato | `CamposContatoDto` | `Email` (`Email`, 80), `Telefone` (`Phone`, 40), `Cargo` (`Title`, 128) |
| Oportunidade | `CamposOportunidadeDto` | `Etapa` (`StageName`, 255), `Valor` (`Amount`), `DataFechamento` (`CloseDate`) |

- **Item do lote (Fase 4):** `Atualizacao<Objeto>Dto(IdCrm, Campos)`.
- **Validação**, pelas regras compartilhadas do `RuleBuilderExtensions` (as mesmas valerão para os campos do lote):
  - pelo menos um campo preenchido ("Informe pelo menos um campo para atualizar.");
  - texto informado não pode ser vazio, só espaços nem `#N/A` (`TextoAlteravel`; no Bulk, `#N/A` apaga o campo);
  - tamanho e formato de cada campo (`EmailAlteravel` para o e-mail, valor ≥ 0 com até 2 casas decimais, data em
    `yyyy-MM-dd`).
- **Só alteração na v1:** o registro precisa existir no Salesforce. Criar registros e **limpar** um campo ficam como
  evolução.
- **Regras do Salesforce** (validation rules, campos obrigatórios, permissões, picklists restritas) são aplicadas por
  ele. Na atualização imediata, a recusa vira 422; no lote, vira uma falha por registro. O setor (`Industry`) e a etapa
  (`StageName`) padrão não são picklists restritas: o hub não confere os valores, e o Salesforce grava o que vier.

### Atualização imediata

Uma ação auditada ([ADR-0042](adr/0042-conector-salesforce-sincrono.md)), no padrão da gestão de usuários: o handler
recebe o autor no `Request`, envia o `PATCH` sem ler o registro antes e grava `Sucesso` ou `Falha` na auditoria. O
`Request` é plano (`AtualizarContaRequest(IdCrm, Nome, Telefone, Site, Setor, Autor)`), montado pelo controller a partir
do `CamposContaDto` do corpo, e o `ToString()` dele não leva os valores.

```csharp
namespace IntegrationHub.Application.Commands.Contas.AtualizarConta;

public sealed class AtualizarContaHandler(ICrmContaPort crm, IIntegrationHubMetrics metricas, IMessageBus bus)
{
    [NonTransactional]
    public async Task Handle(AtualizarContaRequest request)
    {
        var campos = new CamposContaDto(request.Nome, request.Telefone, request.Site, request.Setor);
        var registro = RegistrarAuditoriaRequest.Iniciar(
                AcaoAuditoria.Atualizar, ObjetoAuditoria.Conta, request.Autor, AlvoAuditoriaDto.SoId(request.IdCrm))
            with { CamposAlterados = CamposAlterados(campos) };
        try
        {
            // Depois de enviado, o PATCH espera a resposta do Salesforce mesmo se quem chamou desistir.
            var resultado = await crm.AtualizarAsync(request.IdCrm, campos, CancellationToken.None);
            metricas.RegistrarAtualizacaoImediata(ObjetoAuditoria.Conta, resultado);
            if (!resultado.Encontrado)
                throw new NotFoundException("contas.conta_nao_encontrada", "Conta não encontrada no Salesforce.");
            if (resultado.Erro is not null)
                throw new RejeitadoPeloCrmException(resultado.Erro);
        }
        catch (Exception)
        {
            // A atualização falhou: o registro fica como Falha, mesmo se quem chamou desistir da requisição.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        // O Salesforce já mudou: o registro sai mesmo se quem chamou desistir da requisição.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);
    }

    // Os nomes dos campos enviados, nunca os valores ("nome", "telefone", "site", "setor").
    private static List<string> CamposAlterados(CamposContaDto campos) => ...;
}
```

| Situação | Resposta | Auditoria |
|---|---|---|
| Atualizado | 204 | `Sucesso` |
| Registro não existe, está na lixeira ou o id é de outro objeto | 404 `contas.conta_nao_encontrada`, `contatos.contato_nao_encontrado` ou `oportunidades.oportunidade_nao_encontrada`, com "<Objeto> não encontrado(a) no Salesforce." | `Falha` |
| Salesforce recusou (validation rule, campo obrigatório, permissão, picklist restrita) | 422 "Recusado pelo CRM" (`comum.rejeitado_pelo_crm`), com os erros do Salesforce no `detail` | `Falha` |
| Salesforce indisponível ou tempo esgotado | 503 `comum.salesforce_indisponivel` (`ServiceUnavailableException`, traduzida no conector; [PADROES-API.md](PADROES-API.md#5-erros-problemdetails-rfc-9457)); a alteração pode ter sido aplicada | `Falha` |
| Defeito ou configuração (401 depois de renovar o token, 403 que não é de cota) | 500 `comum.erro_interno` | `Falha` |
| Corpo ou `idCrm` inválido, sem token, sem `hub.admin` ou acima do limite | 400, 401, 403 ou 429, sem chamar o Salesforce | Nenhum registro |

- **Sem mudança real:** todo `PATCH` válido vai ao Salesforce e grava `Sucesso`, mesmo com os valores que o registro já
  tem; saber que nada mudou custaria uma leitura a mais. Repetir o mesmo `PATCH` é seguro.
- **Falha ao gravar o `Sucesso`:** fica fora do `try` e sobe como 500, sem registro de `Falha`; a alteração ficou no
  Salesforce.

### Atualização em lote

| Passo | Quem | Onde | O que faz |
|---|---|---|---|
| 1 | `Atualizar<Objetos>EmLoteHandler` | Api | Recebe a via do endpoint (Collections em `atualizacoes-em-lote`, Bulk em `atualizacoes-em-massa`), valida o limite dela, gera o conteúdo no formato do Salesforce, cria a `AtualizacaoEmLote` (`Recebida`) e envia `EnviarAtualizacaoEmLoteCommand`, no mesmo commit. Responde 202 + `Location` |
| 2a | `EnviarAtualizacaoEmLoteHandler` (via **Collections**) | Fila `enviar-atualizacao-em-lote` | Envia os registros em grupos de 200 e grava o resultado por registro: o lote termina aqui (`Concluida`, `ConcluidaComFalhas`) |
| 2b | `EnviarAtualizacaoEmLoteHandler` (via **Bulk**) | Mesma fila | Cria o job (e **grava o `JobIdCrm` na hora**), envia o CSV e fecha o job: `EnviadaAoCrm` |
| 3 | `AcompanharAtualizacoesEmLoteHandler` | Job do Hangfire, a cada 1 min | Para cada lote Bulk `EnviadaAoCrm`: consulta o job; terminado, baixa as falhas (e os não processados, se o job falhou; se foi abortado, calcula os não processados pelos `IdsCrm` do lote menos o `successfulResults` e o `failedResults`, [ADR-0034](adr/0034-nao-processados-de-job-bulk-abortado.md)) e finaliza o lote |
| 4 | `ExpirarAtualizacoesNaoEnviadasHandler` e o acompanhamento | Mesmo job | Lote parado em `Recebida` há mais de 1 h (mensagem foi para a DLQ) é resolvido ([abaixo](#envio-interrompido)) |

O cliente acompanha por `GET /api/v1/atualizacoes-em-lote/{id}` e vê as falhas por registro em
`GET /api/v1/atualizacoes-em-lote/{id}/falhas`.

#### Envio interrompido

O envio pode falhar no meio (rede, Salesforce fora do ar) depois de já ter feito parte do trabalho. Cada situação tem
um tratamento que **nunca aplica o mesmo job duas vezes**:

| Situação na nova tentativa (ou na expiração) | Tratamento |
|---|---|
| Collections: parte dos grupos de 200 já foi enviada | A nova tentativa reenvia tudo. Repetir uma alteração com os mesmos valores não muda o resultado final |
| Bulk: o lote ainda não tem `JobIdCrm` | Cria o job normalmente |
| Bulk: o job está `Open` (o CSV pode ou não ter chegado) | **Aborta** esse job (um job aberto nunca processa nada) e cria outro |
| Bulk: o job já foi fechado (`UploadComplete`, `InProgress`, `JobComplete`, `Failed`) | **Não cria outro:** registra o envio e passa a acompanhar esse job |
| Mensagem foi para a DLQ e o lote ficou `Recebida` por mais de 1 h | Sem job: vira `Falhou` ("O envio não foi concluído; reenviar o mesmo lote é seguro"). Com job: o acompanhamento aplica a regra das duas linhas acima |

#### AtualizacaoEmLote

| Campo | Tipo | Observação |
|---|---|---|
| `Id` | `Guid` (v7) | |
| `Objeto` | `ObjetoCrm` | `Conta`, `Contato`, `Oportunidade` |
| `Via` | `ViaAtualizacao` | `Collections` ou `Bulk` |
| `Status` | `StatusAtualizacaoEmLote` | Ver ciclo abaixo |
| `TotalRegistros` | `int` | Quantos registros vieram no pedido |
| `IdsCrm` | Lista de `string` | Ids enviados, sem nenhum outro campo. Guardados até a finalização, para calcular os não processados de job Bulk abortado ([ADR-0034](adr/0034-nao-processados-de-job-bulk-abortado.md)) |
| `Conteudo` | `string?` | JSON (Collections) ou CSV (Bulk) pronto para o Salesforce. **Apagado** quando o lote é enviado ou finalizado |
| `JobIdCrm` | `string?` | ID do job no Salesforce (só Bulk), gravado assim que o job é criado |
| `RegistrosProcessados`, `RegistrosComFalha` | `int` | Do resultado |
| `Falhas` | Lista de `FalhaAtualizacao(IdCrm, Erro)` | Tabela `atualizacoes_em_lote_falhas` |
| `Erro` | `string?` | Motivo quando o lote inteiro falha |
| `SolicitadaPor` | `string` | `sub` do usuário no Keycloak (só o ID) |
| `RecebidaEm`, `AtualizadaEm`, `FinalizadaEm` | `DateTimeOffset` | UTC |

```
Collections:  Criar() ─► Recebida ──Finalizar()──► Concluida · ConcluidaComFalhas · Falhou
Bulk:         Criar() ─► Recebida ──RegistrarJob(jobId)──► Recebida ──RegistrarEnvio()──► EnviadaAoCrm ──Finalizar()──► ...
```

```csharp
namespace IntegrationHub.Domain.AtualizacoesEmLote;

public sealed class AtualizacaoEmLote : Entity
{
    private readonly List<FalhaAtualizacao> _falhas = [];
    private readonly List<string> _idsCrm = [];

    private AtualizacaoEmLote() { }

    public ObjetoCrm Objeto { get; private set; }
    public ViaAtualizacao Via { get; private set; }
    public StatusAtualizacaoEmLote Status { get; private set; }
    public int TotalRegistros { get; private set; }
    public string? Conteudo { get; private set; }
    public string? JobIdCrm { get; private set; }
    public int RegistrosProcessados { get; private set; }
    public int RegistrosComFalha { get; private set; }
    public string? Erro { get; private set; }
    public string SolicitadaPor { get; private set; } = string.Empty;
    public DateTimeOffset RecebidaEm { get; private set; }
    public DateTimeOffset AtualizadaEm { get; private set; }
    public DateTimeOffset? FinalizadaEm { get; private set; }
    public IReadOnlyList<FalhaAtualizacao> Falhas => _falhas;
    public IReadOnlyList<string> IdsCrm => _idsCrm;

    public static AtualizacaoEmLote Criar(
        ObjetoCrm objeto, ViaAtualizacao via, IReadOnlyList<string> idsCrm, string conteudo, string solicitadaPor,
        DateTimeOffset agora)
    {
        var lote = new AtualizacaoEmLote
        {
            Id = Guid.CreateVersion7(agora),
            Objeto = objeto,
            Via = via,
            Status = StatusAtualizacaoEmLote.Recebida,
            TotalRegistros = idsCrm.Count,
            Conteudo = conteudo,
            SolicitadaPor = solicitadaPor,
            RecebidaEm = agora,
            AtualizadaEm = agora
        };
        lote._idsCrm.AddRange(idsCrm);
        return lote;
    }

    public void RegistrarJob(string jobIdCrm, DateTimeOffset agora)
    {
        CheckRule(new SomenteAtualizacaoRecebidaPodeSerEnviadaRule(Status));

        JobIdCrm = jobIdCrm;
        AtualizadaEm = agora;
    }

    public void RegistrarEnvio(DateTimeOffset agora)
    {
        CheckRule(new SomenteAtualizacaoRecebidaPodeSerEnviadaRule(Status));

        Status = StatusAtualizacaoEmLote.EnviadaAoCrm;
        Conteudo = null;
        AtualizadaEm = agora;
    }

    public void Finalizar(int registrosProcessados, IReadOnlyList<FalhaAtualizacao> falhas, string? erro, DateTimeOffset agora)
    {
        CheckRule(new AtualizacaoFinalizadaNaoPodeMudarRule(Status));

        _falhas.AddRange(falhas);
        RegistrosProcessados = registrosProcessados;
        RegistrosComFalha = falhas.Count;
        Erro = erro;
        Status = erro is not null ? StatusAtualizacaoEmLote.Falhou
            : falhas.Count == 0 ? StatusAtualizacaoEmLote.Concluida
            : StatusAtualizacaoEmLote.ConcluidaComFalhas;
        Conteudo = null;
        _idsCrm.Clear();
        AtualizadaEm = agora;
        FinalizadaEm = agora;
    }
}
```

#### Regras

| Regra | Código | HTTP |
|---|---|---|
| `SomenteAtualizacaoRecebidaPodeSerEnviadaRule` | `atualizacoes_em_lote.envio_nao_permitido` | 422 (interno) |
| `AtualizacaoFinalizadaNaoPodeMudarRule` | `atualizacoes_em_lote.atualizacao_finalizada` | 422 (interno) |
| Lote não encontrado | `atualizacoes_em_lote.atualizacao_nao_encontrada` | 404 |

## 5. Exportações

Arquivo CSV gerado **a partir da cópia local** (contas, contatos ou oportunidades), em segundo plano, para download
([ADR-0031](adr/0031-exportacao-assincrona-com-arquivo-no-postgresql.md)). Não gasta cota do Salesforce.

| Passo | Quem | O que faz |
|---|---|---|
| 1 | `POST /api/v1/<objeto>/exportacoes?<filtros>` → `Exportar<Objetos>Handler` (Api) | Cria a `Exportacao` (`Solicitada`, com os filtros) e envia `GerarExportacaoCommand`, no mesmo commit. Responde 202 + `Location` |
| 2 | `GerarExportacaoHandler` `[NonTransactional]`, fila `gerar-exportacao` | Lê a cópia local em fluxo, escreve o CSV e grava o arquivo com `FinalizarExportacaoRequest` (`Concluida`, ou `Falhou` se passar do limite de linhas) |
| 3 | `GET /api/v1/exportacoes/{id}` e `GET /api/v1/exportacoes/{id}/arquivo` | Situação e download (`text/csv`), só para quem pediu |
| 4 | `ExpirarExportacoesJob` (Hangfire, de hora em hora) | Apaga o arquivo das exportações vencidas (24 h) e marca `Expirada` |

| Campo | Tipo | Observação |
|---|---|---|
| `Id` | `Guid` (v7) | |
| `Objeto` | `ObjetoCrm` | |
| `Filtros` | `string` (JSON) | Os filtros usados, para auditoria |
| `Status` | `StatusExportacao` | `Solicitada`, `Concluida`, `Falhou`, `Expirada` |
| `TotalLinhas` | `int` | |
| `NomeArquivo` | `string?` | `contas-20261203-1315.csv` |
| `Arquivo` | `byte[]?` | Conteúdo do CSV (`bytea`); apagado ao expirar |
| `Erro` | `string?` | |
| `SolicitadaPor` | `string` | `sub` do usuário; só ele baixa o arquivo |
| `SolicitadaEm`, `ConcluidaEm`, `ExpiraEm` | `DateTimeOffset` | UTC |

```csharp
namespace IntegrationHub.Domain.Exportacoes;

public sealed class Exportacao : Entity
{
    private Exportacao() { }

    public ObjetoCrm Objeto { get; private set; }
    public string Filtros { get; private set; } = string.Empty;
    public StatusExportacao Status { get; private set; }
    public int TotalLinhas { get; private set; }
    public string? NomeArquivo { get; private set; }
    public byte[]? Arquivo { get; private set; }
    public string? Erro { get; private set; }
    public string SolicitadaPor { get; private set; } = string.Empty;
    public DateTimeOffset SolicitadaEm { get; private set; }
    public DateTimeOffset? ConcluidaEm { get; private set; }
    public DateTimeOffset? ExpiraEm { get; private set; }

    public static Exportacao Solicitar(ObjetoCrm objeto, string filtros, string solicitadaPor, DateTimeOffset agora) => new()
    {
        Id = Guid.CreateVersion7(agora),
        Objeto = objeto,
        Filtros = filtros,
        Status = StatusExportacao.Solicitada,
        SolicitadaPor = solicitadaPor,
        SolicitadaEm = agora
    };

    public void Concluir(string nomeArquivo, byte[] arquivo, int totalLinhas, TimeSpan validade, DateTimeOffset agora)
    {
        CheckRule(new SomenteExportacaoSolicitadaPodeSerFinalizadaRule(Status));

        Status = StatusExportacao.Concluida;
        NomeArquivo = nomeArquivo;
        Arquivo = arquivo;
        TotalLinhas = totalLinhas;
        ConcluidaEm = agora;
        ExpiraEm = agora + validade;
    }

    public void Falhar(string motivo, DateTimeOffset agora)
    {
        CheckRule(new SomenteExportacaoSolicitadaPodeSerFinalizadaRule(Status));

        Status = StatusExportacao.Falhou;
        Erro = motivo;
        ConcluidaEm = agora;
    }
}
```

- **Expiração em massa:** o `ExpirarExportacoesHandler` usa `ExecuteUpdateAsync` no repositório (apaga o arquivo e
  muda o status de todas as vencidas numa instrução), sem carregar os arquivos na memória.
- **Leitura sem o arquivo:** a consulta de situação projeta só os metadados; o `Arquivo` só é lido no download.
- **Limite:** no máximo `MaximoDeLinhas` (200 mil) por exportação; acima disso, `Falhou` pedindo filtros mais
  específicos. Para arquivos maiores, a evolução é guardar em armazenamento de objetos (S3, Azure Blob).
- **Formato:** CSV padrão (vírgula, ponto decimal, datas ISO 8601), UTF-8 com BOM para o Excel reconhecer a
  codificação. As colunas são as propriedades do DTO de consulta.

| Regra | Código | HTTP |
|---|---|---|
| `SomenteExportacaoSolicitadaPodeSerFinalizadaRule` | `exportacoes.finalizacao_nao_permitida` | 422 (interno) |
| Exportação não encontrada, de outro usuário ou expirada (no download) | `exportacoes.exportacao_nao_encontrada` | 404 |

## 6. Consultas na hora

Leads, casos e produtos/preços são consultados **direto no Salesforce** a cada requisição, sem cópia local
([ADR-0019](adr/0019-consultas-copia-local-ou-na-hora.md)):

| Endpoint | Objeto no Salesforce |
|---|---|
| `GET /api/v1/leads`, `/leads/{idCrm}` | `Lead` |
| `GET /api/v1/casos`, `/casos/{idCrm}` | `Case` |
| `GET /api/v1/produtos`, `/produtos/{idCrm}` | `Product2` |
| `GET /api/v1/produtos/{idCrm}/precos` | `PricebookEntry` (com o nome do catálogo de preços), lido com o produto numa consulta só |

- **Campos:** lead com `idCrm`, `nome`, `empresa`, `email`, `telefone`, `status`, `origem` e `criadoEm`; caso com `idCrm`,
  `numero`, `assunto`, `status`, `prioridade`, `origem`, `contaIdCrm`, `criadoEm` e `fechadoEm`, sem a descrição;
  produto com `idCrm`, `nome`, `codigo`, `familia` e `ativo`; preço com `idCrm`, `catalogo`, `precoUnitario` e `ativo`,
  só das entradas ativas em catálogos ativos.
- **Não encontrado:** 404 `leads.lead_nao_encontrado`, `casos.caso_nao_encontrado` ou `produtos.produto_nao_encontrado`,
  com "<Objeto> não encontrado no Salesforce."; o id de outro objeto também dá 404.
- **Salesforce indisponível:** 503 `comum.salesforce_indisponivel`, com "Não foi possível falar com o Salesforce. Tente
  de novo em alguns minutos." (`ServiceUnavailableException`, também na cota de API esgotada).
- **Auditoria:** cada consulta que passa da validação grava um registro com a ação `Consultar`, o objeto (`Lead`, `Caso`,
  `Produto` ou `PrecoProduto`) e o idCrm quando a rota tem `{idCrm}`, com `Sucesso` (inclusive lista vazia) ou `Falha`
  (404, 503 e 500), sem filtros, SOQL, paginação nem os valores lidos.
- **Paginação limitada:** o Salesforce não pula mais de 2.000 registros (`OFFSET`), então páginas além disso devolvem 400
  (`comum.validacao`), pedindo filtros mais específicos ([PADROES-API.md](PADROES-API.md#3-paginação)).
- **Cota:** cada consulta é uma chamada à API do Salesforce. Se um desses objetos passar a ser muito consultado, ele
  ganha cópia local seguindo o padrão de Conta.

## 7. Valores fixos

| Enum | Valores |
|---|---|
| `PerfilUsuario` | `SemPerfil`, `Analista`, `Administrador` |
| `AcaoAuditoria` | `Criar`, `Editar`, `TrocarPerfil`, `Desativar`, `Reativar`, `RedefinirSenha`, `Excluir` (gestão de usuários), `Atualizar` (atualização imediata) e `Consultar` (consultas na hora) |
| `ObjetoAuditoria` | `Usuario`, `Conta`, `Contato`, `Oportunidade`, `Lead`, `Caso`, `Produto`, `PrecoProduto` |
| `ResultadoAuditoria` | `Sucesso`, `Falha` |
| `ObjetoCrm` (Fase 3) | `Conta`, `Contato`, `Oportunidade` |
| `GatilhoSincronizacao` | `Manual`, `Agendado` |
| `StatusSincronizacao` | `EmAndamento`, `Concluida`, `Falhou` |
| `ResultadoRegistroSincronizado` | `Inserido`, `Atualizado`, `Ignorado`, `Excluido` |
| `ViaAtualizacao` | `Collections`, `Bulk` |
| `StatusAtualizacaoEmLote` | `Recebida`, `EnviadaAoCrm`, `Concluida`, `ConcluidaComFalhas`, `Falhou` |
| `StatusExportacao` | `Solicitada`, `Concluida`, `Falhou`, `Expirada` |

## 8. Configuração

```json
"Sincronismo": {
  "TamanhoPagina": 2000,
  "MargemDeSeguranca": "00:05:00",
  "TempoMaximoSemProgresso": "00:30:00"
},
"AtualizacoesEmLote": {
  "MaximoDeRegistrosCollections": 2000,
  "MaximoDeRegistrosBulk": 10000,
  "TempoMaximoParaEnvio": "01:00:00"
},
"Exportacoes": {
  "MaximoDeLinhas": 200000,
  "Validade": "1.00:00:00"
}
```

Seções das Fases 3 e 4, lidas como `SincronismoOptions`, `AtualizacoesEmLoteOptions` e `ExportacoesOptions` (em
`Application/Common/Options`), validadas na subida; cada uma entra com o assunto dela. O
`AtualizacoesEmLoteOptions.MaximoDeRegistros(via)` devolve o limite da via, usado pelos validators dos lotes. Os
intervalos dos jobs ficam em [JOBS.md](JOBS.md#2-jobs). Hoje a `Application` lê só a seção `Bootstrap` (o primeiro
administrador, [seção 9](#9-usuários-e-auditoria)).

## 9. Usuários e auditoria

Os usuários vivem no Keycloak; o hub os lê e altera pela Admin API e não guarda cópia
([ADR-0041](adr/0041-gestao-de-usuarios-papeis-e-auditoria.md)). O que fica no domínio são o perfil, as travas de acesso
e o registro de auditoria, que também guarda a atualização imediata e as consultas ao Salesforce.

### Perfil

O `PerfilUsuario` (`Domain/Usuarios`) é a língua do hub para os papéis do Keycloak:

| Perfil | Papéis do usuário no Keycloak |
|---|---|
| `Administrador` | `hub.admin` direto (que inclui o `hub.analista`), mesmo com o `hub.analista` junto |
| `Analista` | Só o `hub.analista` |
| `SemPerfil` | Nenhum dos dois (por exemplo, quando a atribuição falhou na criação) |

Criar e trocar o perfil aceitam só `Analista` e `Administrador`. O adapter do Keycloak converte papéis em perfil e de
volta; o núcleo não conhece o nome dos papéis.

### Travas de acesso

Ficam em `Domain/Usuarios/Rules` e são conferidas pelo `TravaAcessoHelper` (`ConferirRetirada`, com o autor, o alvo e
os administradores ativos) antes de trocar o perfil para um sem `hub.admin`, desativar ou excluir. Os administradores
ativos são os ids que o Keycloak devolve na hora.

| Regra | Quebra quando | Código (422) |
|---|---|---|
| `ProprioAcessoNaoPodeMudarRule` | O alvo é quem faz a ação; sem autor (a subida da Api), não quebra | `usuarios.proprio_acesso` |
| `HubMantemAdministradorAtivoRule` | O alvo é o único `hub.admin` ativo | `usuarios.sem_administrador_ativo` |

O helper confere as duas, nessa ordem, e lança a `BusinessRuleViolationException` da primeira que quebrar. Quem é
administrador por grupo do Keycloak não entra na conta, o que deixa a trava do lado seguro. **Limite aceito:** duas ações
ao mesmo tempo podem deixar o realm sem administrador ativo; o primeiro administrador da subida seguinte recria o acesso.

### RegistroAuditoria

`Domain/Auditoria`, tabela `integrationhub.registros_auditoria`. Só de inserção: nenhum método muda um registro depois de
criado, e a tabela não tem coluna de versão.

| Propriedade | Tipo | Coluna | Origem |
|---|---|---|---|
| `Id` | `Guid` | `id` (PK) | `Guid.CreateVersion7(agora)` |
| `Quando` | `DateTimeOffset` | `quando timestamptz` | O `TimeProvider`, em UTC |
| `Acao` | `AcaoAuditoria` | `acao varchar(40)`, texto | A ação (a seção 7 lista os valores) |
| `Objeto` | `ObjetoAuditoria` | `objeto varchar(40)`, texto | `Usuario` nas ações de usuário; `Conta`, `Contato` ou `Oportunidade` na atualização imediata; `Lead`, `Caso`, `Produto` ou `PrecoProduto` nas consultas (a seção 7 lista os valores) |
| `AutorId` | `string?` | `autor_id varchar(64)` | O `sub` do token; nulo na subida da Api |
| `AutorNome` | `string` | `autor_nome varchar(511)` | A claim `name` (ou o `preferred_username`); "Sistema (subida)" no primeiro administrador |
| `AlvoId` | `string?` | `alvo_id varchar(64)` | O id do Keycloak nas ações de usuário (nulo quando a criação falhou); o idCrm do registro no Salesforce na atualização imediata e nas consultas com `{idCrm}` (nulo nas consultas de lista) |
| `AlvoNome`, `AlvoEmail` | `string?` | `alvo_nome varchar(511)`, `alvo_email varchar(255)` | Como estavam antes da ação, para o registro continuar legível depois de uma edição ou exclusão; os tamanhos são os máximos do Keycloak (nome e sobrenome de até 255 cada, mais o espaço). Nulos no Salesforce, que guarda só o idCrm |
| `Resultado` | `ResultadoAuditoria` | `resultado varchar(20)`, texto | `Sucesso` ou `Falha` |
| `CamposAlterados` | `string[]` | `campos_alterados text[]` | Na edição e na atualização imediata, só os nomes (`nome`, `sobrenome`, `email`; `telefone`, `site`, `setor`, `cargo`, `etapa`, `valor`, `dataFechamento`), nunca os valores |
| `Perfil` | `PerfilUsuario?` | `perfil varchar(20)`, texto | O perfil dado em `Criar` e `TrocarPerfil` |
| `TraceId` | `string?` | `trace_id varchar(32)` | O trace id W3C da atividade atual, o que o Grafana procura |

```csharp
public static RegistroAuditoria Registrar(
    AcaoAuditoria acao, ObjetoAuditoria objeto, string? autorId, string autorNome, string? alvoId, string? alvoNome,
    string? alvoEmail, ResultadoAuditoria resultado, IReadOnlyCollection<string> camposAlterados, PerfilUsuario? perfil,
    string? traceId, DateTimeOffset agora)
```

- **Enums como texto** no banco: o registro continua legível e não depende da ordem do enum.
- **Índices:** `quando` (lista do mais recente e período) e `(acao, quando)` (filtro por ação). O filtro "quem fez" é
  pelo começo do nome (`ILIKE` com `LikeHelper.ComecaCom`), sem índice próprio: o período já restringe.
- **Sem chave estrangeira:** o alvo é o id do Keycloak ou o idCrm do Salesforce, e o nome e o e-mail do usuário ficam
  guardados para depois da exclusão.

**Regras da gravação** (o código está em [CONVENCOES-CODIGO.md](CONVENCOES-CODIGO.md#7-application)):
- quem grava é só o `RegistrarAuditoriaRequest`, com transação própria, chamado pelo handler `[NonTransactional]` da ação
  depois dela (`Sucesso`) ou no `catch` que relança a exceção (`Falha`);
- viram registro as ações que passaram da validação e da autorização: o sucesso e as recusas 404, 409, 422, 503 e 500;
  o 400 da validação, o 401, o 403 e o 429 não. A ação de usuário sem mudança não grava; o `PATCH` do Salesforce sem
  mudança real grava, porque vai ao Salesforce;
- na criação em que o perfil não pôde ser dado, ficam dois registros: `Criar` com `Sucesso` e `TrocarPerfil` com
  `Falha`;
- a leitura (`GET /api/v1/auditoria`, só `hub.admin`) vem do `IRegistroAuditoriaQueries`, do mais recente ao mais
  antigo, com o id como desempate; sem período, os últimos 7 dias;
- a atualização imediata (`Atualizar`) e as consultas ao Salesforce (`Consultar`) usam o mesmo padrão, com o alvo só pelo
  idCrm; nas Fases 3 e 4, os lotes, o sincronismo manual e as exportações gravam as próprias ações do mesmo jeito. A
  retenção fica para a Fase 5.

## Referências

- Salesforce: [System Fields (SystemModstamp)](https://developer.salesforce.com/docs/atlas.en-us.object_reference.meta/object_reference/system_fields.htm),
  [queryAll](https://developer.salesforce.com/docs/atlas.en-us.api_rest.meta/api_rest/resources_queryall.htm),
  [Recycle Bin](https://help.salesforce.com/s/articleView?id=xcloud.home_delete.htm&type=5),
  [Bulk API 2.0: quando usar](https://developer.salesforce.com/docs/platform/api-asynch/guide/asynch-api-intro.html).
- Demais links em [REFERENCIAS.md](REFERENCIAS.md).
