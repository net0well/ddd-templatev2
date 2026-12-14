import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatTableHarness } from '@angular/material/table/testing';
import { provideRouter } from '@angular/router';
import { UsuarioResumo } from '../dados/usuario';
import { TabelaUsuariosComponent } from './tabela-usuarios.component';

const usuarios: UsuarioResumo[] = [
  {
    id: '6f0e8a52-3b1d-4c9e-8a7f-1d2c3b4a5e60',
    nome: 'Admin',
    sobrenome: 'Teste',
    email: 'admin.teste@integrationhub.local',
    perfil: 'Administrador',
    ativo: true,
  },
  {
    id: '7a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d',
    nome: 'Fábio',
    sobrenome: 'Nogueira',
    email: 'fabio.nogueira@exemplo.com',
    perfil: 'Analista',
    ativo: false,
  },
  {
    id: '8b2c3d4e-5f6a-4b7c-9d8e-0f1a2b3c4d5e',
    nome: 'Paulo',
    sobrenome: 'Moreira',
    email: 'paulo.moreira@exemplo.com',
    perfil: 'SemPerfil',
    ativo: true,
  },
];

describe('TabelaUsuariosComponent', () => {
  let fixture: ComponentFixture<TabelaUsuariosComponent>;
  let carregador: HarnessLoader;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    fixture = TestBed.createComponent(TabelaUsuariosComponent);
    fixture.componentRef.setInput('usuarios', usuarios);
    carregador = TestbedHarnessEnvironment.loader(fixture);
    await fixture.whenStable();
  });

  it('deve mostrar nome email perfil e situacao de cada usuario', async () => {
    const tabela = await carregador.getHarness(MatTableHarness);

    const colunas = await tabela.getCellTextByColumnName();

    expect([colunas['nome'], colunas['email'], colunas['perfil'], colunas['situacao']]).toEqual([
      { headerText: ['Nome'], footerText: [], text: ['Admin Teste', 'Fábio Nogueira', 'Paulo Moreira'] },
      {
        headerText: ['E-mail'],
        footerText: [],
        text: ['admin.teste@integrationhub.local', 'fabio.nogueira@exemplo.com', 'paulo.moreira@exemplo.com'],
      },
      { headerText: ['Perfil'], footerText: [], text: ['Administrador', 'Analista', 'Sem perfil'] },
      { headerText: ['Situação'], footerText: [], text: ['Ativo', 'Desativado', 'Ativo'] },
    ]);
  });

  it('deve levar o nome de cada usuario ao detalhe dele', () => {
    const tela = fixture.nativeElement as HTMLElement;

    const enderecos = Array.from(tela.querySelectorAll<HTMLAnchorElement>('td.mat-column-nome a')).map((link) =>
      link.getAttribute('href'),
    );

    expect(enderecos).toEqual(usuarios.map((usuario) => `/usuarios/${usuario.id}`));
  });

  it('deve juntar no resumo do celular o nome o email o perfil e a situacao', async () => {
    const tabela = await carregador.getHarness(MatTableHarness);
    const tela = fixture.nativeElement as HTMLElement;

    const resumo = (await tabela.getCellTextByColumnName())['resumo'];
    const enderecos = Array.from(tela.querySelectorAll<HTMLAnchorElement>('td.mat-column-resumo a')).map((link) =>
      link.getAttribute('href'),
    );

    expect(resumo.headerText).toEqual(['Nome']);
    expect(resumo.text.map((texto) => texto.replace(/\s+/g, ' '))).toEqual([
      'Admin Testeadmin.teste@integrationhub.localAdministrador Ativo',
      'Fábio Nogueirafabio.nogueira@exemplo.comAnalista Desativado',
      'Paulo Moreirapaulo.moreira@exemplo.comSem perfil Ativo',
    ]);
    expect(enderecos).toEqual(usuarios.map((usuario) => `/usuarios/${usuario.id}`));
  });
});
