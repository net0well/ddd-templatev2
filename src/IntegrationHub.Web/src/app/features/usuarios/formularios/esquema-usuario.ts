import { SchemaPathTree, apply, email, maxLength, required, schema } from '@angular/forms/signals';
import { DadosUsuario, PerfilEscolhido } from '../dados/usuario';

// Campos do diálogo de criar: o perfil fica vazio até o admin escolher.
export interface CamposNovoUsuario extends DadosUsuario {
  perfil: PerfilEscolhido | '';
}

// Nome, sobrenome e e-mail, com os limites da Api. O limite vem antes do formato: o e-mail longo demais mostra
// primeiro o limite.
function regrasDados(campo: SchemaPathTree<DadosUsuario>): void {
  required(campo.nome, { message: 'Informe o nome.' });
  maxLength(campo.nome, 100, { message: 'Use no máximo 100 caracteres.' });
  required(campo.sobrenome, { message: 'Informe o sobrenome.' });
  maxLength(campo.sobrenome, 100, { message: 'Use no máximo 100 caracteres.' });
  required(campo.email, { message: 'Informe o e-mail.' });
  maxLength(campo.email, 254, { message: 'Use no máximo 254 caracteres.' });
  email(campo.email, { message: 'Informe um e-mail válido.' });
}

// Editar: nome, sobrenome e e-mail.
export const esquemaDadosUsuario = schema<DadosUsuario>(regrasDados);

// Criar: os dados e o perfil.
export const esquemaNovoUsuario = schema<CamposNovoUsuario>((campo) => {
  apply(campo, esquemaDadosUsuario);
  required(campo.perfil, { message: 'Escolha o perfil.' });
});
