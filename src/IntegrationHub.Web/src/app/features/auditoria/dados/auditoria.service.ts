import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable, catchError, throwError } from 'rxjs';
import { Pagina } from '../../../shared/paginador/pagina';
import { problemaApi } from '../../../shared/regras/problema-api';
import { FiltroAuditoria, RegistroAuditoria } from './registro-auditoria';

const registrosPorPagina = 50;

// Consulta da auditoria da Api, pelo repasse do Bff. A resposta de erro chega à tela como ProblemaApi; o 401 fica com o
// interceptor, que leva ao login.
@Service()
export class AuditoriaService {
  private readonly http = inject(HttpClient);

  // Do mais recente ao mais antigo. Sem conexão, o status do problema é 0.
  listar(filtros: FiltroAuditoria, pagina: number): Observable<Pagina<RegistroAuditoria>> {
    let params = new HttpParams().set('de', filtros.de).set('ate', filtros.ate);
    if (filtros.acao) params = params.set('acao', filtros.acao);
    if (filtros.autor.trim()) params = params.set('autor', filtros.autor.trim());
    params = params.set('pagina', pagina).set('tamanhoPagina', registrosPorPagina);

    return this.http
      .get<Pagina<RegistroAuditoria>>('/api/v1/auditoria', { params })
      .pipe(
        catchError((erro: unknown) =>
          throwError(() => (erro instanceof HttpErrorResponse ? problemaApi(erro.status, erro.error) : erro)),
        ),
      );
  }
}
