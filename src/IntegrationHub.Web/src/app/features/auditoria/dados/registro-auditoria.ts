import { Perfil } from '../../usuarios/dados/usuario';

// JSON da auditoria da Api (/api/v1/auditoria); os valores vêm como o nome do enum.
export type AcaoAuditoria = 'Criar' | 'Editar' | 'TrocarPerfil' | 'Desativar' | 'Reativar' | 'RedefinirSenha' | 'Excluir';

export type ResultadoAuditoria = 'Sucesso' | 'Falha';

export interface RegistroAuditoria {
  id: string;
  // Data e hora em ISO 8601, em UTC.
  quando: string;
  acao: AcaoAuditoria;
  objeto: 'Usuario';
  autorNome: string;
  // Nome e e-mail do alvo guardados na hora da ação; valem mesmo depois de excluído.
  alvoNome: string | null;
  alvoEmail: string | null;
  resultado: ResultadoAuditoria;
  // Na edição, só os nomes dos campos que mudaram ("nome", "sobrenome", "email"), nunca os valores.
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
