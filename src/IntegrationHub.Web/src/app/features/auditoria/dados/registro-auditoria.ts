import { Perfil } from '../../usuarios/dados/usuario';

// JSON da auditoria da Api (/api/v1/auditoria); os valores vêm como o nome do enum.
export type AcaoAuditoria =
  | 'Criar'
  | 'Editar'
  | 'TrocarPerfil'
  | 'Desativar'
  | 'Reativar'
  | 'RedefinirSenha'
  | 'Excluir'
  | 'Atualizar'
  | 'Consultar';

// O usuário do Keycloak ou o objeto do Salesforce que a ação tocou.
export type ObjetoAuditoria = 'Usuario' | 'Conta' | 'Contato' | 'Oportunidade' | 'Lead' | 'Caso' | 'Produto' | 'PrecoProduto';

export type ResultadoAuditoria = 'Sucesso' | 'Falha';

export interface RegistroAuditoria {
  id: string;
  // Data e hora em ISO 8601, em UTC.
  quando: string;
  acao: AcaoAuditoria;
  objeto: ObjetoAuditoria;
  autorNome: string;
  // O id do Keycloak nas ações de usuário; o idCrm nas ações do Salesforce (nulo na consulta de uma lista).
  alvoId: string | null;
  // Nome e e-mail do alvo guardados na hora da ação; valem mesmo depois de excluído.
  alvoNome: string | null;
  alvoEmail: string | null;
  resultado: ResultadoAuditoria;
  // Na edição e na atualização, só os nomes dos campos ("nome", "sobrenome", "email", "telefone"...), nunca os valores.
  camposAlterados: string[];
  // O perfil dado em "Criar" e "Trocar perfil".
  perfil: Perfil | null;
  traceId: string | null;
}

// Filtros da consulta, já como a Api os recebe.
export interface FiltroAuditoria {
  // Instantes em UTC terminados em "Z": "de" inclusive, "ate" exclusive.
  de: string;
  ate: string;
  // Nulo: todas as ações.
  acao: AcaoAuditoria | null;
  // Começo do nome de quem fez; vazio: todos.
  autor: string;
}
