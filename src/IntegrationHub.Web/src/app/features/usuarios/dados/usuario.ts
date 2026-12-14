// JSON dos usuários da Api (/api/v1/usuarios). "SemPerfil": usuário sem nenhum dos dois papéis do hub.
export type Perfil = 'Administrador' | 'Analista' | 'SemPerfil';

// Perfil que o admin escolhe ao criar ou ao trocar.
export type PerfilEscolhido = Exclude<Perfil, 'SemPerfil'>;

// Linha da lista de usuários.
export interface UsuarioResumo {
  id: string;
  nome: string;
  sobrenome: string;
  email: string;
  perfil: Perfil;
  ativo: boolean;
}

export interface Usuario extends UsuarioResumo {
  // Data e hora em ISO 8601, em UTC.
  criadoEm: string;
  trocaSenhaPendente: boolean;
  // Tem papel do client realm-management: só muda pelo console do Keycloak.
  administradorKeycloak: boolean;
}

// Corpo da edição.
export interface DadosUsuario {
  nome: string;
  sobrenome: string;
  email: string;
}

// Corpo da criação.
export interface NovoUsuario extends DadosUsuario {
  perfil: PerfilEscolhido;
}

// A senha temporária só existe nestas respostas: a tela a mostra uma vez e não a guarda.
export interface UsuarioCriado {
  id: string;
  senhaTemporaria: string;
  // Falso quando o usuário foi criado, mas o perfil não pôde ser atribuído.
  perfilAtribuido: boolean;
}

export interface SenhaTemporaria {
  senhaTemporaria: string;
}
