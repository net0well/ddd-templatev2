import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Usuario } from '../dados/usuario';
import { DadosUsuarioComponent } from './dados-usuario.component';

const ana: Usuario = {
  id: '6f0e8a52-3b1d-4c9e-8a7f-1d2c3b4a5e60',
  nome: 'Ana',
  sobrenome: 'Souza',
  email: 'ana.souza@exemplo.com',
  perfil: 'Analista',
  ativo: true,
  criadoEm: '2026-12-09T14:21:07Z',
  trocaSenhaPendente: true,
  administradorKeycloak: false,
};

@Component({
  imports: [DadosUsuarioComponent],
  template: `<ih-dados-usuario [usuario]="usuario()" />`,
})
class TelaComDadosComponent {
  readonly usuario = signal(ana);
}

describe('DadosUsuarioComponent', () => {
  let fixture: ComponentFixture<TelaComDadosComponent>;

  beforeEach(async () => {
    fixture = TestBed.createComponent(TelaComDadosComponent);
    await fixture.whenStable();
  });

  function campos(): [string, string][] {
    const linhas = (fixture.nativeElement as HTMLElement).querySelectorAll('ih-dados-usuario dl > div');
    return Array.from(linhas, (linha) => [
      linha.querySelector('dt')?.textContent?.trim() ?? '',
      linha.querySelector('dd')?.textContent?.replace(/\s+/g, ' ').trim() ?? '',
    ]);
  }

  it('deve mostrar os dados com criado em utc e a troca de senha pendente so quando pendente', async () => {
    const pendente = campos();

    fixture.componentInstance.usuario.set({ ...ana, trocaSenhaPendente: false });
    await fixture.whenStable();

    expect(pendente).toEqual([
      ['Nome', 'Ana'],
      ['Sobrenome', 'Souza'],
      ['E-mail', 'ana.souza@exemplo.com'],
      ['Perfil', 'Analista'],
      ['Situação', 'Ativo Troca de senha pendente'],
      ['Criado em', '09/12/2026 14:21:07 UTC'],
    ]);
    expect(campos()[4]).toEqual(['Situação', 'Ativo']);
  });

  it('deve mostrar o desativado e o usuario sem perfil', async () => {
    fixture.componentInstance.usuario.set({
      ...ana,
      perfil: 'SemPerfil',
      ativo: false,
      trocaSenhaPendente: false,
      criadoEm: '2026-11-03T23:59:59.999Z',
    });
    await fixture.whenStable();

    expect(campos().slice(3)).toEqual([
      ['Perfil', 'Sem perfil'],
      ['Situação', 'Desativado'],
      ['Criado em', '03/11/2026 23:59:59 UTC'],
    ]);
  });
});
