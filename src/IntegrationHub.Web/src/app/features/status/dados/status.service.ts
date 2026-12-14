import { HttpClient, HttpStatusCode } from '@angular/common/http';
import { Service, inject } from '@angular/core';
import { Observable, catchError, map, of, timeout } from 'rxjs';
import { Dependencia, ResultadoConsulta, Status } from './status';

// A Api que não responde em 10 s conta como indisponível naquela consulta.
const limiteDaConsultaMs = 10_000;

@Service()
export class StatusService {
  private readonly http = inject(HttpClient);

  // Uma consulta ao GET /api/v1/status pelo repasse do Bff. Só o 200 com um status válido vira "ok"; a Api fora, lenta,
  // com outro status ou com um corpo que não é o status vira "api-indisponivel". O 401 fica com o interceptor, que leva
  // ao login: a consulta termina sem resultado.
  consultar(): Observable<ResultadoConsulta> {
    return this.http.get<unknown>('/api/v1/status', { observe: 'response' }).pipe(
      timeout(limiteDaConsultaMs),
      map((resposta): ResultadoConsulta =>
        resposta.status === HttpStatusCode.Ok && ehStatus(resposta.body)
          ? { situacao: 'ok', status: resposta.body, verificadoEm: new Date() }
          : apiIndisponivel(),
      ),
      catchError(() => of(apiIndisponivel())),
    );
  }
}

function apiIndisponivel(): ResultadoConsulta {
  return { situacao: 'api-indisponivel', verificadoEm: new Date() };
}

// Campo obrigatório ausente, nulo ou de outro tipo não vira status pela metade.
function ehStatus(corpo: unknown): corpo is Status {
  if (!ehObjeto(corpo)) return false;

  return (
    typeof corpo['aplicacao'] === 'string' &&
    typeof corpo['ambiente'] === 'string' &&
    textoOuNulo(corpo['versao']) &&
    textoOuNulo(corpo['dataDaVersao']) &&
    Array.isArray(corpo['conectores']) &&
    corpo['conectores'].every((conector) => typeof conector === 'string') &&
    Array.isArray(corpo['dependencias']) &&
    corpo['dependencias'].every(ehDependencia)
  );
}

function ehDependencia(item: unknown): item is Dependencia {
  return (
    ehObjeto(item) &&
    typeof item['nome'] === 'string' &&
    (item['situacao'] === 'Conectado' || item['situacao'] === 'Erro') &&
    typeof item['tempoDeRespostaEmMs'] === 'number'
  );
}

function ehObjeto(valor: unknown): valor is Record<string, unknown> {
  return typeof valor === 'object' && valor !== null;
}

function textoOuNulo(valor: unknown): boolean {
  return valor === null || typeof valor === 'string';
}
