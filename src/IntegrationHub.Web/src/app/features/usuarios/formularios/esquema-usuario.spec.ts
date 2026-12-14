import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FieldTree, form } from '@angular/forms/signals';
import { DadosUsuario } from '../dados/usuario';
import { CamposNovoUsuario, esquemaDadosUsuario, esquemaNovoUsuario } from './esquema-usuario';

function novoUsuario(campos: CamposNovoUsuario): FieldTree<CamposNovoUsuario> {
  return TestBed.runInInjectionContext(() => form(signal(campos), esquemaNovoUsuario));
}

function edicao(campos: DadosUsuario): FieldTree<DadosUsuario> {
  return TestBed.runInInjectionContext(() => form(signal(campos), esquemaDadosUsuario));
}

// Mensagens de cada campo, na ordem em que a tela as mostraria.
function mensagens(formulario: FieldTree<DadosUsuario> | FieldTree<CamposNovoUsuario>): Record<string, string[]> {
  return {
    nome: formulario.nome().errors().map((erro) => erro.message ?? erro.kind),
    sobrenome: formulario.sobrenome().errors().map((erro) => erro.message ?? erro.kind),
    email: formulario.email().errors().map((erro) => erro.message ?? erro.kind),
  };
}

// E-mail válido com o tamanho pedido: 64 caracteres antes do @ e o domínio em partes de até 63.
function emailCom(tamanho: number): string {
  const dominio = `${'b'.repeat(63)}.${'c'.repeat(63)}.${'d'.repeat(tamanho - 64 - 1 - 63 - 1 - 63 - 1)}`;

  return `${'a'.repeat(64)}@${dominio}`;
}

describe('esquemaUsuario', () => {
  it('deve recusar nome e sobrenome vazios ou acima de 100 e email vazio invalido ou acima de 254', () => {
    const vazio = novoUsuario({ nome: '', sobrenome: '', email: '', perfil: 'Analista' });
    const longo = novoUsuario({
      nome: 'n'.repeat(101),
      sobrenome: 's'.repeat(101),
      email: emailCom(255),
      perfil: 'Analista',
    });
    const invalido = edicao({ nome: 'Lívia', sobrenome: 'Prado', email: 'livia.prado.exemplo.com' });

    expect(mensagens(vazio)).toEqual({
      nome: ['Informe o nome.'],
      sobrenome: ['Informe o sobrenome.'],
      email: ['Informe o e-mail.'],
    });
    expect(emailCom(255)).toHaveLength(255);
    expect(mensagens(longo)).toEqual({
      nome: ['Use no máximo 100 caracteres.'],
      sobrenome: ['Use no máximo 100 caracteres.'],
      email: ['Use no máximo 254 caracteres.', 'Informe um e-mail válido.'],
    });
    expect(mensagens(invalido)).toEqual({ nome: [], sobrenome: [], email: ['Informe um e-mail válido.'] });
    expect([vazio().valid(), longo().valid(), invalido().valid()]).toEqual([false, false, false]);
  });

  it('deve aceitar nome e sobrenome com 100 caracteres e email com 254', () => {
    const noLimite = novoUsuario({
      nome: 'n'.repeat(100),
      sobrenome: 's'.repeat(100),
      email: emailCom(254),
      perfil: 'Administrador',
    });

    expect(emailCom(254)).toHaveLength(254);
    expect(mensagens(noLimite)).toEqual({ nome: [], sobrenome: [], email: [] });
    expect(noLimite().valid()).toBe(true);
  });

  it('deve exigir o perfil so ao criar', () => {
    const semPerfil = novoUsuario({ nome: 'Ana', sobrenome: 'Teste', email: 'ana.teste@exemplo.com', perfil: '' });
    const editado = edicao({ nome: 'Ana', sobrenome: 'Teste', email: 'ana.teste@exemplo.com' });

    expect(semPerfil.perfil().errors().map((erro) => erro.message)).toEqual(['Escolha o perfil.']);
    expect(semPerfil().valid()).toBe(false);
    expect(editado().valid()).toBe(true);
  });
});
