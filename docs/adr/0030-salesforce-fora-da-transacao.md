# ADR-0030: Salesforce fora da transação: handler `[NonTransactional]` e gravação por `Request`

- **Status:** Aceita
- **Data:** 2026-12-03

## Contexto

Com a transação automática do Wolverine ([ADR-0007](0007-transacao-e-outbox-do-wolverine.md)), todo handler que usa o
banco roda dentro de uma transação. Um handler que chama o Salesforce dentro dela:
- prende uma conexão do PostgreSQL enquanto espera a resposta (às vezes muitos segundos);
- perde todo o trabalho se a última chamada falhar (por exemplo, a página 40 de um sincronismo).

A documentação do Wolverine oferece o atributo `[NonTransactional]` para tirar um handler da transação automática. Ela
também chama de **antipadrão**, em geral, usar `InvokeAsync` dentro de um handler, porque isso esconde uma transação
aninhada e divide uma unidade de trabalho em duas que podem falhar separadas.

## Decisão

- **Handler que chama o Salesforce ou faz trabalho longo** (gerar exportação) leva `[NonTransactional]`: o Wolverine não
  abre transação, não chama `SaveChangesAsync` e não liga o outbox a esse handler.
- **Gravação por `Request`:** cada resultado é gravado chamando um `Request` de gravação com `bus.InvokeAsync`. O
  Wolverine executa esse `Request` na hora, com o seu próprio contexto, o seu próprio `DbContext` e a sua própria
  transação.
- **Aqui a divisão é intencional:** cada página do sincronismo, cada registro do envio do lote e o arquivo da
  exportação são unidades de trabalho independentes, e é isso que permite retomar de onde parou.
- **Condições obrigatórias**, verificadas por teste de arquitetura:
  1. `InvokeAsync` de `Request` de gravação só dentro de handler `[NonTransactional]` (nunca dentro de handler com
     transação, onde viraria a transação escondida que a documentação condena);
  2. handler `[NonTransactional]` **não envia mensagem** (`SendAsync`). Sem a transação, o Wolverine 6 grava a mensagem
     no outbox só depois que o handler termina e a descarta se essa gravação falhar. Quem precisa enviar é um `Request`
     com transação;
  3. o `Request` de gravação é curto: lê o que precisa, altera pelo repositório e termina.

## Consequências

**Positivas:**
- nenhuma conexão de banco presa durante chamadas ao Salesforce;
- progresso salvo a cada passo e retomada sem perder trabalho;
- o código continua linear, sem `SaveChanges` nem `IUnitOfWork` nos handlers.

**Negativas e riscos:**
- quem lê o código precisa saber que cada `InvokeAsync` é uma transação separada (por isso as regras acima e o teste de
  arquitetura);
- uma falha entre duas gravações deixa o trabalho pela metade, por isso cada fluxo é desenhado para ser repetido sem
  efeito duplicado (marca d'água, `JobIdCrm`, status `Solicitada`).

## Alternativas consideradas

- **`DbContext` e `SaveChangesAsync` direto no handler `[NonTransactional]`:** é o caminho que a documentação do
  Wolverine sugere para vários commits num laço. Foi recusado para manter a regra "handler não chama `SaveChanges`".
- **`IDbContextOutbox` explícito:** grava dados e mensagens juntos sem a transação automática, mas reintroduz a unidade
  de trabalho manual que o time recusou ([ADR-0007](0007-transacao-e-outbox-do-wolverine.md)).
- **Cada página como uma mensagem na fila:** isola as páginas, mas multiplica mensagens e perde a ordem da leitura.
- **Chamar o Salesforce dentro da transação:** mais simples, mas prende conexões e perde o progresso.

## Referências

- [Wolverine: EF Core transactional middleware (`[NonTransactional]`)](https://wolverinefx.net/guide/durability/efcore/transactional-middleware.html)
- [Wolverine: Best practices (`InvokeAsync` dentro de handler)](https://wolverinefx.net/introduction/best-practices.html)
- [Wolverine: Durable messaging (mensagens de handler sem transação)](https://wolverinefx.net/guide/durability/)
