import { ItemMenu, SecaoMenu, itensMenu } from './itens-menu';

const linksDoAdmin = [
  { nome: 'Painel do Aspire', url: 'https://localhost:17044/login?t=token' },
  { nome: 'Grafana', url: 'https://grafana.exemplo.com/d/hub' },
];

function resumo(secoes: SecaoMenu[]): string[] {
  return secoes.map((secao) => `${secao.titulo}: ${secao.itens.map((item) => item.nome).join(', ')}`);
}

function item(secoes: SecaoMenu[], nome: string): ItemMenu {
  const achado = secoes.flatMap((secao) => secao.itens).find((candidato) => candidato.nome === nome);
  if (!achado) throw new Error(`Item ${nome} fora do menu`);
  return achado;
}

describe('itensMenu', () => {
  it('deve montar as secoes do menu na ordem', () => {
    const secoes = itensMenu(true, linksDoAdmin);

    expect(resumo(secoes)).toEqual([
      'Monitoramento: Status',
      'Integrações: Sincronizações, Lotes, Exportações',
      'Operação: Hangfire',
      'Administração: Usuários',
      'Ferramentas: Swagger, Painel do Aspire, Grafana',
    ]);
    expect(item(secoes, 'Status')).toEqual({
      nome: 'Status',
      icone: 'monitor_heart',
      rota: '/rest',
      endereco: null,
      novaAba: false,
      emBreve: false,
      dica: null,
    });
    expect(resumo(itensMenu(true, []))).toContain('Ferramentas: Swagger');
  });

  it('deve marcar em breve e sem link os itens futuros', () => {
    const secoes = itensMenu(true, linksDoAdmin);

    const futuros = ['Sincronizações', 'Lotes', 'Exportações', 'Hangfire', 'Usuários'].map((nome) => item(secoes, nome));

    expect(futuros.map((futuro) => [futuro.nome, futuro.icone])).toEqual([
      ['Sincronizações', 'sync'],
      ['Lotes', 'inventory_2'],
      ['Exportações', 'file_download'],
      ['Hangfire', 'schedule'],
      ['Usuários', 'manage_accounts'],
    ]);
    for (const futuro of futuros) {
      expect(futuro.emBreve).toBe(true);
      expect(futuro.rota).toBeNull();
      expect(futuro.endereco).toBeNull();
      expect(futuro.dica).toBeNull();
    }
    expect(item(secoes, 'Status').emBreve).toBe(false);
  });

  it('deve habilitar as ferramentas so para hub admin', () => {
    const doAdmin = itensMenu(true, linksDoAdmin);
    const semPapel = itensMenu(false, [
      { nome: 'Painel do Aspire', url: null },
      { nome: 'Grafana', url: null },
    ]);

    expect(item(doAdmin, 'Swagger')).toEqual({
      nome: 'Swagger',
      icone: 'api',
      rota: null,
      endereco: '/swagger',
      novaAba: false,
      emBreve: false,
      dica: null,
    });
    expect(item(doAdmin, 'Grafana')).toEqual({
      nome: 'Grafana',
      icone: 'insights',
      rota: null,
      endereco: 'https://grafana.exemplo.com/d/hub',
      novaAba: true,
      emBreve: false,
      dica: null,
    });
    for (const nome of ['Swagger', 'Painel do Aspire', 'Grafana']) {
      expect(item(semPapel, nome).rota).toBeNull();
      expect(item(semPapel, nome).endereco).toBeNull();
      expect(item(semPapel, nome).emBreve).toBe(false);
      expect(item(semPapel, nome).dica).toBe('Disponível para hub.admin');
    }
    expect(resumo(semPapel).at(-1)).toBe('Ferramentas: Swagger, Painel do Aspire, Grafana');
  });
});
