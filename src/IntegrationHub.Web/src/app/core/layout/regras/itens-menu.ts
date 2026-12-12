import { LinkSessao } from '../../sessao/sessao';

export interface ItemMenu {
  nome: string;
  // Nome do ícone do Material Icons.
  icone: string;
  // Rota do app, pelo roteador.
  rota: string | null;
  // Endereço fora do roteador: página do servidor, com recarga completa, ou link externo. Sem rota nem endereço, o
  // item aparece desabilitado.
  endereco: string | null;
  novaAba: boolean;
  emBreve: boolean;
  // Por que o item está desabilitado, quando é por falta de papel.
  dica: string | null;
}

export interface SecaoMenu {
  titulo: string;
  itens: ItemMenu[];
}

const semPapel = 'Disponível para hub.admin';

function rota(nome: string, icone: string, caminho: string): ItemMenu {
  return { nome, icone, rota: caminho, endereco: null, novaAba: false, emBreve: false, dica: null };
}

function emBreve(nome: string, icone: string): ItemMenu {
  return { nome, icone, rota: null, endereco: null, novaAba: false, emBreve: true, dica: null };
}

// Página do app só para o hub.admin: sem o papel, aparece desabilitada e sem rota nem endereço.
function administracao(nome: string, icone: string, caminho: string, hubAdmin: boolean): ItemMenu {
  return hubAdmin
    ? rota(nome, icone, caminho)
    : { nome, icone, rota: null, endereco: null, novaAba: false, emBreve: false, dica: semPapel };
}

// Sem o hub.admin, o Swagger e os links aparecem desabilitados e sem endereço: o link do painel do Aspire leva o token
// de login dele.
function ferramenta(nome: string, icone: string, endereco: string | null, novaAba: boolean): ItemMenu {
  return {
    nome,
    icone,
    rota: null,
    endereco,
    novaAba: novaAba && endereco !== null,
    emBreve: false,
    dica: endereco === null ? semPapel : null,
  };
}

export function itensMenu(hubAdmin: boolean, links: LinkSessao[]): SecaoMenu[] {
  return [
    { titulo: 'Monitoramento', itens: [rota('Status', 'monitor_heart', '/rest')] },
    {
      titulo: 'Integrações',
      itens: [emBreve('Sincronizações', 'sync'), emBreve('Lotes', 'inventory_2'), emBreve('Exportações', 'file_download')],
    },
    { titulo: 'Operação', itens: [emBreve('Hangfire', 'schedule')] },
    {
      titulo: 'Administração',
      itens: [
        administracao('Usuários', 'manage_accounts', '/usuarios', hubAdmin),
        administracao('Auditoria', 'fact_check', '/auditoria', hubAdmin),
      ],
    },
    {
      titulo: 'Ferramentas',
      itens: [
        ferramenta('Swagger', 'api', hubAdmin ? '/swagger' : null, false),
        ...links.map((link) => ferramenta(link.nome, 'insights', hubAdmin ? link.url : null, true)),
      ],
    },
  ];
}
