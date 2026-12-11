import { Component, computed, input, linkedSignal } from '@angular/core';
import { outputFromObservable, toObservable } from '@angular/core/rxjs-interop';
import { FormField, debounce, form, maxLength } from '@angular/forms/signals';
import { MatButton } from '@angular/material/button';
import {
  MatDateRangeInput,
  MatDateRangePicker,
  MatDatepickerToggle,
  MatEndDate,
  MatStartDate,
} from '@angular/material/datepicker';
import { MatFormField, MatLabel, MatSuffix } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { distinctUntilChanged, filter } from 'rxjs';
import { AcaoAuditoria, FiltroAuditoria } from '../dados/registro-auditoria';
import { Periodo, dataDoCalendario, diaDoCalendario, limitesUtc } from '../regras/periodo-auditoria';
import { acoesAuditoria } from '../regras/rotulos-auditoria';

interface CamposFiltro {
  // Vazios enquanto o admin escolhe o período no calendário ou quando o dia digitado não existe.
  de: Date | null;
  ate: Date | null;
  // Vazio: todas as ações.
  acao: AcaoAuditoria | '';
  autor: string;
}

const esperaDeQuemFezMs = 300;

function camposPadrao(periodo: Periodo): CamposFiltro {
  return { de: dataDoCalendario(periodo.de), ate: dataDoCalendario(periodo.ate), acao: '', autor: '' };
}

function mesmoFiltro(a: FiltroAuditoria, b: FiltroAuditoria): boolean {
  return a.de === b.de && a.ate === b.ate && a.acao === b.acao && a.autor === b.autor;
}

// Período, ação e quem fez; cada mudança emite os três filtros juntos, já como a Api os recebe.
@Component({
  host: { class: 'barra-filtros' },
  imports: [
    FormField,
    MatButton,
    MatDateRangeInput,
    MatDateRangePicker,
    MatDatepickerToggle,
    MatEndDate,
    MatFormField,
    MatInput,
    MatLabel,
    MatStartDate,
    MatSuffix,
  ],
  selector: 'ih-filtros-auditoria',
  styleUrl: './filtros-auditoria.component.scss',
  templateUrl: './filtros-auditoria.component.html',
})
export class FiltrosAuditoriaComponent {
  // Período de quando a página abriu; "Limpar filtros" volta a ele.
  readonly padrao = input.required<Periodo>();

  private readonly campos = linkedSignal(() => camposPadrao(this.padrao()));
  protected readonly formulario = form(this.campos, (campo) => {
    debounce(campo.autor, esperaDeQuemFezMs);
    maxLength(campo.autor, 100);
  });
  protected readonly acoes = acoesAuditoria;

  // Nulo enquanto falta um dos dias ou o início passa do fim: nada vai à Api.
  private readonly filtro = computed<FiltroAuditoria | null>(() => {
    const { de, ate, acao, autor } = this.campos();
    if (!de || !ate || de > ate) return null;

    return { ...limitesUtc(diaDoCalendario(de), diaDoCalendario(ate)), acao: acao || null, autor: autor.trim() };
  });

  // Emite ao abrir e a cada mudança que muda a consulta.
  readonly filtrar = outputFromObservable(
    toObservable(this.filtro).pipe(
      filter((filtro): filtro is FiltroAuditoria => filtro !== null),
      distinctUntilChanged(mesmoFiltro),
    ),
  );

  protected limpar(): void {
    this.campos.set(camposPadrao(this.padrao()));
  }
}
