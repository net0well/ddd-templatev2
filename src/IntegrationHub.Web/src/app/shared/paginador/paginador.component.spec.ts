import { HarnessLoader } from '@angular/cdk/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { PaginadorComponent } from './paginador.component';

describe('PaginadorComponent', () => {
  let fixture: ComponentFixture<PaginadorComponent>;
  let carregador: HarnessLoader;
  let emitidas: number[];

  async function abrir(pagina: number, temProximaPagina: boolean): Promise<void> {
    fixture = TestBed.createComponent(PaginadorComponent);
    fixture.componentRef.setInput('pagina', pagina);
    fixture.componentRef.setInput('temProximaPagina', temProximaPagina);
    emitidas = [];
    fixture.componentInstance.paginaMudou.subscribe((nova) => emitidas.push(nova));
    carregador = TestbedHarnessEnvironment.loader(fixture);
    await fixture.whenStable();
  }

  function botao(texto: string): Promise<MatButtonHarness> {
    return carregador.getHarness(MatButtonHarness.with({ text: new RegExp(texto) }));
  }

  function textoDaPagina(): string {
    return (fixture.nativeElement as HTMLElement).querySelector('.pagina')?.textContent?.trim() ?? '';
  }

  it('deve desabilitar anterior e ir para a segunda na primeira pagina', async () => {
    await abrir(1, true);
    const anterior = await botao('Anterior');
    const proxima = await botao('Próxima');

    await anterior.click();
    await proxima.click();

    expect(await anterior.isDisabled()).toBe(true);
    expect(await proxima.isDisabled()).toBe(false);
    expect(textoDaPagina()).toBe('Página 1');
    expect(emitidas).toEqual([2]);
  });

  it('deve ir para a anterior e para a proxima numa pagina do meio', async () => {
    await abrir(3, true);
    const anterior = await botao('Anterior');
    const proxima = await botao('Próxima');

    await anterior.click();
    await proxima.click();

    expect(await anterior.isDisabled()).toBe(false);
    expect(await proxima.isDisabled()).toBe(false);
    expect(textoDaPagina()).toBe('Página 3');
    expect(emitidas).toEqual([2, 4]);
  });

  it('deve desabilitar proxima e voltar para a anterior na ultima pagina', async () => {
    await abrir(5, false);
    const anterior = await botao('Anterior');
    const proxima = await botao('Próxima');

    await proxima.click();
    await anterior.click();

    expect(await anterior.isDisabled()).toBe(false);
    expect(await proxima.isDisabled()).toBe(true);
    expect(textoDaPagina()).toBe('Página 5');
    expect(emitidas).toEqual([4]);
    // Sem total: a página não diz quantos registros ou páginas existem.
    expect((fixture.nativeElement as HTMLElement).textContent).not.toMatch(/ de \d/);
  });
});
