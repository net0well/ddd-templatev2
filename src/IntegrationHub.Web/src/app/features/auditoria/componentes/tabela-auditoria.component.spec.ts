import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatTableHarness } from '@angular/material/table/testing';
import { RegistroAuditoria } from '../dados/registro-auditoria';
import { TabelaAuditoriaComponent } from './tabela-auditoria.component';

@Component({
  imports: [TabelaAuditoriaComponent],
  template: `<ih-tabela-auditoria [registros]="registros()" />`,
})
class AnfitriaoComponent {
  readonly registros = signal<RegistroAuditoria[]>([]);
}

const troca: RegistroAuditoria = {
  id: '01938a52-3b1d-7c9e-8a7f-1d2c3b4a5e60',
  quando: '2026-12-10T15:22:25.123+00:00',
  acao: 'TrocarPerfil',
  objeto: 'Usuario',
  autorNome: 'Admin Teste',
  alvoId: '0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77',
  alvoNome: 'Tatiane Gomes',
  alvoEmail: 'tatiane.gomes@exemplo.com',
  resultado: 'Sucesso',
  camposAlterados: [],
  perfil: 'Administrador',
  traceId: 'f17cf7c75511da9f565c73ad3e62217b',
};

const edicao: RegistroAuditoria = {
  ...troca,
  id: '01938a52-3b1d-7c9e-8a7f-1d2c3b4a5e61',
  quando: '2026-12-09T18:38:06+00:00',
  acao: 'Editar',
  autorNome: 'Mariana Costa',
  camposAlterados: ['sobrenome', 'email'],
  perfil: null,
  traceId: 'bd31e65c4646738b206037276df806f6',
};

const recusa: RegistroAuditoria = {
  ...troca,
  id: '01938a52-3b1d-7c9e-8a7f-1d2c3b4a5e62',
  quando: '2026-12-09T10:18:02+00:00',
  acao: 'Desativar',
  autorNome: 'Mariana Costa',
  alvoNome: 'Renata Freitas',
  alvoEmail: 'renata.freitas@exemplo.com',
  resultado: 'Falha',
  perfil: null,
  traceId: '1ca5f4b2567f0440b6c63b3b0eb0e641',
};

// Atualização imediata e consultas: o alvo é o objeto do Salesforce e o idCrm, sem nome nem e-mail.
const atualizacaoContato: RegistroAuditoria = {
  ...troca,
  id: '01938a52-3b1d-7c9e-8a7f-1d2c3b4a5e63',
  quando: '2026-12-14T19:05:00+00:00',
  acao: 'Atualizar',
  objeto: 'Contato',
  alvoId: '003gL00001MkfZGQAZ',
  alvoNome: null,
  alvoEmail: null,
  camposAlterados: ['email', 'cargo'],
  perfil: null,
  traceId: '4bf92f3577b34da6a3ce929d0e0e4736',
};

const consultaLead: RegistroAuditoria = {
  ...atualizacaoContato,
  id: '01938a52-3b1d-7c9e-8a7f-1d2c3b4a5e64',
  acao: 'Consultar',
  objeto: 'Lead',
  alvoId: '00QgL00000m8lSjUAI',
  camposAlterados: [],
};

describe('TabelaAuditoriaComponent', () => {
  let fixture: ComponentFixture<AnfitriaoComponent>;

  async function mostrar(registros: RegistroAuditoria[]): Promise<MatTableHarness> {
    fixture = TestBed.createComponent(AnfitriaoComponent);
    fixture.componentInstance.registros.set(registros);
    await fixture.whenStable();

    return TestbedHarnessEnvironment.loader(fixture).getHarness(MatTableHarness);
  }

  async function celulas(tabela: MatTableHarness): Promise<string[][]> {
    return (await tabela.getCellTextByIndex()).map((linha) => linha.map((texto) => texto.replace(/\s+/g, ' ').trim()));
  }

  it('deve mostrar quando quem acao com perfil alvo resultado e trace id', async () => {
    const tabela = await mostrar([troca, edicao, recusa]);
    const [cabecalho] = await tabela.getHeaderRows();
    const selos = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.mat-column-resultado .situacao')];
    const traces = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.mat-column-traceId code')];

    expect(await cabecalho.getCellTextByIndex()).toEqual(['Quando', 'Quem', 'Ação', 'Alvo', 'Resultado', 'traceId']);
    expect(await celulas(tabela)).toEqual([
      [
        '10/12/2026 15:22:25 UTC',
        'Admin Teste',
        'Trocar perfil → Administrador',
        'Tatiane Gomes tatiane.gomes@exemplo.com',
        'Sucesso',
        'f17cf7c75511da9f565c73ad3e62217b',
      ],
      [
        '09/12/2026 18:38:06 UTC',
        'Mariana Costa',
        'Editar Campos: e-mail, sobrenome',
        'Tatiane Gomes tatiane.gomes@exemplo.com',
        'Sucesso',
        'bd31e65c4646738b206037276df806f6',
      ],
      [
        '09/12/2026 10:18:02 UTC',
        'Mariana Costa',
        'Desativar',
        'Renata Freitas renata.freitas@exemplo.com',
        'Falha',
        '1ca5f4b2567f0440b6c63b3b0eb0e641',
      ],
    ]);
    // O selo do resultado tem a cor dele; o traceId vai em fonte monoespaçada.
    expect(selos.map((selo) => [selo.classList.contains('situacao-ok'), selo.classList.contains('situacao-erro')])).toEqual([
      [true, false],
      [true, false],
      [false, true],
    ]);
    expect(traces).toHaveLength(3);
  });

  it('deve mostrar a atualizacao com os campos o objeto e o id crm', async () => {
    const tabela = await mostrar([atualizacaoContato]);

    expect((await celulas(tabela))[0].slice(2, 5)).toEqual(['Atualizar Campos: cargo, e-mail', 'Contato 003gL00001MkfZGQAZ', 'Sucesso']);
    // O idCrm vai no detalhe do alvo, como o e-mail do usuário.
    expect((fixture.nativeElement as HTMLElement).querySelector('td.mat-column-alvo .detalhe')?.textContent?.trim()).toBe(
      '003gL00001MkfZGQAZ',
    );
  });

  it('deve continuar mostrando nome email e perfil nas acoes de usuario', async () => {
    const tabela = await mostrar([troca, atualizacaoContato, recusa]);
    const linhas = await celulas(tabela);

    expect([linhas[0].slice(2, 4), linhas[2].slice(2, 4)]).toEqual([
      ['Trocar perfil → Administrador', 'Tatiane Gomes tatiane.gomes@exemplo.com'],
      ['Desativar', 'Renata Freitas renata.freitas@exemplo.com'],
    ]);
  });

  it('deve mostrar a consulta com o objeto e o id crm quando houver', async () => {
    const lista: RegistroAuditoria = { ...consultaLead, id: '01938a52-3b1d-7c9e-8a7f-1d2c3b4a5e65', alvoId: null };
    const precos: RegistroAuditoria = {
      ...consultaLead,
      id: '01938a52-3b1d-7c9e-8a7f-1d2c3b4a5e66',
      objeto: 'PrecoProduto',
      alvoId: '01tgL00000WUBbVQAX',
      resultado: 'Falha',
    };

    const tabela = await mostrar([consultaLead, lista, precos]);

    expect((await celulas(tabela)).map((linha) => linha.slice(2, 5))).toEqual([
      ['Consultar', 'Lead 00QgL00000m8lSjUAI', 'Sucesso'],
      ['Consultar', 'Lead', 'Sucesso'],
      ['Consultar', 'Preços do produto 01tgL00000WUBbVQAX', 'Falha'],
    ]);
  });

  it('deve mostrar um travessao no lugar do alvo e do trace id que o registro nao tem', async () => {
    const semAlvo: RegistroAuditoria = { ...recusa, alvoNome: null, alvoEmail: null, traceId: null };

    const tabela = await mostrar([semAlvo]);

    expect((await celulas(tabela))[0].slice(3)).toEqual(['—', 'Falha', '—']);
  });
  // Nomes e e-mails longos (como "Primeiro Administrador" e "admin.teste@integrationhub.local") quebram a linha, e a
  // tabela cabe no painel em 1440 px sem esconder o traceId.
  it('deve deixar o autor e o e-mail do alvo quebrarem a linha', async () => {
    await mostrar([{ ...troca, autorNome: 'Primeiro Administrador', alvoEmail: 'admin.teste@integrationhub.local' }]);
    const tela = fixture.nativeElement as HTMLElement;

    const quem = getComputedStyle(tela.querySelector('td.mat-column-quem') as HTMLElement);
    const email = getComputedStyle(tela.querySelector('td.mat-column-alvo .detalhe') as HTMLElement);

    expect(quem.whiteSpace).not.toBe('nowrap');
    expect(email.overflowWrap).toBe('anywhere');
  });
});
