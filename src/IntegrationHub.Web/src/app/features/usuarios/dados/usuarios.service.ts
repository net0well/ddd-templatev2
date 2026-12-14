import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable, catchError, throwError } from 'rxjs';
import { Pagina } from '../../../shared/paginador/pagina';
import { problemaApi } from '../../../shared/regras/problema-api';
import {
  DadosUsuario,
  NovoUsuario,
  PerfilEscolhido,
  SenhaTemporaria,
  Usuario,
  UsuarioCriado,
  UsuarioResumo,
} from './usuario';

const usuariosPorPagina = 20;

const usuarios = '/api/v1/usuarios';

// Chamadas à gestão de usuários da Api, pelo repasse do Bff. A resposta de erro chega à tela como ProblemaApi; o 401
// fica com o interceptor, que leva ao login.
@Service()
export class UsuariosService {
  private readonly http = inject(HttpClient);

  // Busca vazia lista todos.
  listar(busca: string, pagina: number): Observable<Pagina<UsuarioResumo>> {
    let params = new HttpParams().set('pagina', pagina).set('tamanhoPagina', usuariosPorPagina);
    if (busca.trim()) params = params.set('busca', busca.trim());

    return comProblema(this.http.get<Pagina<UsuarioResumo>>(usuarios, { params }));
  }

  obter(id: string): Observable<Usuario> {
    return comProblema(this.http.get<Usuario>(doUsuario(id)));
  }

  criar(novo: NovoUsuario): Observable<UsuarioCriado> {
    return comProblema(this.http.post<UsuarioCriado>(usuarios, novo));
  }

  editar(id: string, dados: DadosUsuario): Observable<void> {
    return comProblema(this.http.put<void>(doUsuario(id), dados));
  }

  trocarPerfil(id: string, perfil: PerfilEscolhido): Observable<void> {
    return comProblema(this.http.put<void>(`${doUsuario(id)}/perfil`, { perfil }));
  }

  desativar(id: string): Observable<void> {
    return comProblema(this.http.post<void>(`${doUsuario(id)}/desativacoes`, null));
  }

  reativar(id: string): Observable<void> {
    return comProblema(this.http.post<void>(`${doUsuario(id)}/reativacoes`, null));
  }

  redefinirSenha(id: string): Observable<SenhaTemporaria> {
    return comProblema(this.http.post<SenhaTemporaria>(`${doUsuario(id)}/senhas-temporarias`, null));
  }

  excluir(id: string): Observable<void> {
    return comProblema(this.http.delete<void>(doUsuario(id)));
  }
}

function doUsuario(id: string): string {
  return `${usuarios}/${encodeURIComponent(id)}`;
}

// Sem conexão, o status é 0.
function comProblema<T>(chamada: Observable<T>): Observable<T> {
  return chamada.pipe(
    catchError((erro: unknown) =>
      throwError(() => (erro instanceof HttpErrorResponse ? problemaApi(erro.status, erro.error) : erro)),
    ),
  );
}
