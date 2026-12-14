import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatDateRangeInputHarness } from '@angular/material/datepicker/testing';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS } from '@angular/material/form-field';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness, MatNativeSelectHarness } from '@angular/material/input/testing';
import { providePtBrDateAdapter } from '../../../shared/datas/pt-br-date-adapter';
import { FiltroAuditoria } from '../dados/registro-auditoria';
import { FiltrosAuditoriaComponent } from './filtros-auditoria.component';

@Component({
  imports: [FiltrosAuditoriaComponent],
  template: `<ih-filtros-auditoria [padrao]="padrao" (filtrar)="emitidos.push($event)" />`,
})
class AnfitriaoComponent {
  readonly padrao = { de: '2026-12-04', ate: '2026-12-10' };
  readonly emitidos: FiltroAuditoria[] = [];
}

// O padrão de 04/12 a 10/12, todas as ações e qualquer autor.
const filtroPadrao: FiltroAuditoria = { de: '2026-12-04T00:00:00Z', ate: '2026-12-11T00:00:00Z', acao: null, autor: '' };

// Fuso do processo de testes, trocado em tempo de execução.
const ambiente = (globalThis as unknown as { process: { env: Record<string, string | undefined> } }).process.env;

describe('FiltrosAuditoriaComponent', () => {
  const fusoOriginal = ambiente['TZ'];
  let fixture: ComponentFixture<AnfitriaoComponent>;
  let carregador: HarnessLoader;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        providePtBrDateAdapter(),
        { provide: MAT_FORM_FIELD_DEFAULT_OPTIONS, useValue: { appearance: 'outline', subscriptSizing: 'dynamic' } },
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
      ],
    });
  });

  afterEach(() => {
    ambiente['TZ'] = fusoOriginal;
  });

  async function montar(): Promise<void> {
    fixture = TestBed.createComponent(AnfitriaoComponent);
    await fixture.whenStable();
    carregador = TestbedHarnessEnvironment.loader(fixture);
  }

  function emitidos(): FiltroAuditoria[] {
    return fixture.componentInstance.emitidos;
  }

  async function periodo(): Promise<MatDateRangeInputHarness> {
    return carregador.getHarness(MatDateRangeInputHarness);
  }

  async function dias(): Promise<string[]> {
    const intervalo = await periodo();

    return [await (await intervalo.getStartInput()).getValue(), await (await intervalo.getEndInput()).getValue()];
  }

  async function acao(): Promise<MatNativeSelectHarness> {
    return carregador.getHarness(MatNativeSelectHarness);
  }

  // O navegador dispara "input" e "change" ao escolher uma opção; o harness só dispara "change", e o [formField] do
  // <select> nativo ouve o "input".
  async function escolherAcao(texto: string): Promise<void> {
    const select = await acao();
    await select.selectOptions({ text: texto });
    await (await select.host()).dispatchEvent('input');
  }

  async function acaoEscolhida(): Promise<string[]> {
    const opcoes = await (await acao()).getOptions({ isSelected: true });

    return Promise.all(opcoes.map((opcao) => opcao.getText()));
  }

  async function quemFez(): Promise<MatInputHarness> {
    const campo = await carregador.getHarness(MatFormFieldHarness.with({ floatingLabelText: 'Quem fez' }));

    return (await campo.getControl(MatInputHarness))!;
  }

  async function esperarQuemFez(): Promise<void> {
    await new Promise((pronto) => setTimeout(pronto, 350));
    await fixture.whenStable();
  }

  it('deve abrir com o periodo padrao e todas as acoes e emitir os filtros em limites utc', async () => {
    await montar();
    const opcoes = await Promise.all((await (await acao()).getOptions()).map((opcao) => opcao.getText()));

    expect(await (await periodo()).getLabel()).toBe('Período (UTC)');
    expect(await dias()).toEqual(['04/12/2026', '10/12/2026']);
    expect(opcoes).toEqual([
      'Todas',
      'Criar',
      'Editar',
      'Trocar perfil',
      'Desativar',
      'Reativar',
      'Redefinir senha',
      'Excluir',
      'Atualizar',
      'Consultar',
    ]);
    expect(await acaoEscolhida()).toEqual(['Todas']);
    expect(await (await quemFez()).getValue()).toBe('');
    expect(emitidos()).toEqual([filtroPadrao]);
  });

  it('deve oferecer atualizar alem das sete acoes de usuario', async () => {
    await montar();
    const opcoes = await Promise.all((await (await acao()).getOptions()).map((opcao) => opcao.getText()));

    await escolherAcao('Atualizar');

    expect(opcoes.slice(1, 9)).toEqual([
      'Criar',
      'Editar',
      'Trocar perfil',
      'Desativar',
      'Reativar',
      'Redefinir senha',
      'Excluir',
      'Atualizar',
    ]);
    expect(await acaoEscolhida()).toEqual(['Atualizar']);
    expect(emitidos()).toEqual([filtroPadrao, { ...filtroPadrao, acao: 'Atualizar' }]);
  });

  it('deve emitir os tres filtros juntos a cada mudanca', async () => {
    await montar();

    await escolherAcao('Desativar');
    const depoisDaAcao = [...emitidos()];
    await (await (await periodo()).getStartInput()).setValue('01/12/2026');
    const depoisDoInicio = [...emitidos()];
    await (await quemFez()).setValue('  Mariana ');
    await esperarQuemFez();

    expect(depoisDaAcao).toEqual([filtroPadrao, { ...filtroPadrao, acao: 'Desativar' }]);
    expect(depoisDoInicio.slice(2)).toEqual([{ ...filtroPadrao, de: '2026-12-01T00:00:00Z', acao: 'Desativar' }]);
    expect(emitidos().slice(3)).toEqual([
      { de: '2026-12-01T00:00:00Z', ate: '2026-12-11T00:00:00Z', acao: 'Desativar', autor: 'Mariana' },
    ]);
  });

  it('deve esperar 300 ms depois de digitar quem fez', async () => {
    await montar();

    const quem = await quemFez();
    const antes = emitidos().length;
    // Digitado sem esperar a tela estabilizar, como alguém digitando.
    const campo = fixture.nativeElement.querySelector('.quem input') as HTMLInputElement;
    campo.value = 'Mar';
    campo.dispatchEvent(new Event('input'));
    await new Promise((pronto) => setTimeout(pronto, 150));
    const aos150ms = emitidos().length;
    await esperarQuemFez();

    expect(await quem.getValue()).toBe('Mar');
    expect([antes, aos150ms]).toEqual([1, 1]);
    expect(emitidos().slice(1)).toEqual([{ ...filtroPadrao, autor: 'Mar' }]);
  });

  it('deve aplicar o periodo escolhido no calendario', async () => {
    await montar();

    const intervalo = await periodo();
    await intervalo.openCalendar();
    const calendario = await intervalo.getCalendar();
    await calendario.selectCell({ text: '2' });
    const comSoOInicio = [...emitidos()];
    await calendario.selectCell({ text: '8' });

    // Escolhido só o início, o fim fica vazio e nada é emitido.
    expect(comSoOInicio).toEqual([filtroPadrao]);
    expect(await dias()).toEqual(['02/12/2026', '08/12/2026']);
    expect(emitidos().slice(1)).toEqual([{ ...filtroPadrao, de: '2026-12-02T00:00:00Z', ate: '2026-12-09T00:00:00Z' }]);
  });

  // A classe leva o verde discreto do tema à faixa do intervalo (estilo global, porque o calendário abre fora da página).
  it('deve abrir o calendario com a classe do estilo da auditoria', async () => {
    await montar();

    await (await periodo()).openCalendar();

    expect(document.querySelector('.cdk-overlay-pane mat-calendar.calendario-auditoria')).not.toBeNull();
  });

  it('deve voltar ao padrao ao limpar os filtros', async () => {
    await montar();
    await escolherAcao('Excluir');
    await (await (await periodo()).getEndInput()).setValue('08/12/2026');
    await (await quemFez()).setValue('Admin');
    await esperarQuemFez();
    const antesDeLimpar = emitidos().at(-1);

    await (await carregador.getHarness(MatButtonHarness.with({ text: 'Limpar filtros' }))).click();

    expect(antesDeLimpar).toEqual({ ...filtroPadrao, ate: '2026-12-09T00:00:00Z', acao: 'Excluir', autor: 'Admin' });
    expect(await dias()).toEqual(['04/12/2026', '10/12/2026']);
    expect(await acaoEscolhida()).toEqual(['Todas']);
    expect(await (await quemFez()).getValue()).toBe('');
    // Sem a espera de quem fez: o padrão volta na hora.
    expect(emitidos().at(-1)).toEqual(filtroPadrao);
  });

  it('deve tomar os dias digitados como dias do calendario fora de utc', async () => {
    // Em Sydney, a meia-noite local de 01/12 ainda é 30/11 em UTC.
    ambiente['TZ'] = 'Australia/Sydney';
    await montar();

    const intervalo = await periodo();
    await (await intervalo.getStartInput()).setValue('01/12/2026');
    await (await intervalo.getEndInput()).setValue('03/12/2026');

    expect(emitidos()[0]).toEqual(filtroPadrao);
    expect(emitidos().at(-1)).toEqual({ ...filtroPadrao, de: '2026-12-01T00:00:00Z', ate: '2026-12-04T00:00:00Z' });
  });
});
