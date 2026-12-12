import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { MediaMatcher } from '@angular/cdk/layout';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { HarnessLoader } from '@angular/cdk/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatSidenavHarness } from '@angular/material/sidenav/testing';
import { Router, provideRouter } from '@angular/router';
import { LayoutComponent } from './layout.component';

@Component({ selector: 'ih-pagina-falsa', template: '<p>Página</p>' })
class PaginaFalsaComponent {}

// Largura da janela: as consultas de largura máxima valem no celular.
function janela(celular: boolean): Pick<MediaMatcher, 'matchMedia'> {
  return {
    matchMedia: (media: string) =>
      ({
        matches: celular && media.includes('max-width'),
        media,
        addListener: () => undefined,
        removeListener: () => undefined,
      }) as unknown as MediaQueryList,
  };
}

describe('LayoutComponent', () => {
  let fixture: ComponentFixture<LayoutComponent>;
  let carregador: HarnessLoader;

  async function abrir(celular: boolean): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'rest', component: PaginaFalsaComponent }]),
        { provide: MediaMatcher, useValue: janela(celular) },
        // Sem animação, o menu termina de abrir antes da navegação, como quando a pessoa toca num item.
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
      ],
    });
    fixture = TestBed.createComponent(LayoutComponent);
    carregador = TestbedHarnessEnvironment.loader(fixture);
    await fixture.whenStable();
  }

  async function estadoDoMenu(menu: MatSidenavHarness): Promise<[boolean, string]> {
    return [await menu.isOpen(), await menu.getMode()];
  }

  it('deve abrir e fechar o menu e comecar fechado no celular', async () => {
    await abrir(false);
    const menuNoDesktop = await carregador.getHarness(MatSidenavHarness);
    const botaoNoDesktop = await carregador.getHarness(MatButtonHarness.with({ selector: '[aria-label="Menu"]' }));
    const desktop = [await estadoDoMenu(menuNoDesktop)];
    await botaoNoDesktop.click();
    desktop.push(await estadoDoMenu(menuNoDesktop));
    await botaoNoDesktop.click();
    desktop.push(await estadoDoMenu(menuNoDesktop));

    TestBed.resetTestingModule();
    await abrir(true);
    const menuNoCelular = await carregador.getHarness(MatSidenavHarness);
    const botaoNoCelular = await carregador.getHarness(MatButtonHarness.with({ selector: '[aria-label="Menu"]' }));
    const celular = [await estadoDoMenu(menuNoCelular)];
    await botaoNoCelular.click();
    celular.push(await estadoDoMenu(menuNoCelular));

    expect(desktop).toEqual([
      [true, 'side'],
      [false, 'side'],
      [true, 'side'],
    ]);
    // No celular o menu fica por cima da página.
    expect(celular).toEqual([
      [false, 'over'],
      [true, 'over'],
    ]);
  });

  it('deve fechar o menu ao navegar no celular e manter aberto no desktop', async () => {
    await abrir(true);
    const menuNoCelular = await carregador.getHarness(MatSidenavHarness);
    await (await carregador.getHarness(MatButtonHarness.with({ selector: '[aria-label="Menu"]' }))).click();
    const abertoAntes = await menuNoCelular.isOpen();
    await TestBed.inject(Router).navigateByUrl('/rest');
    await fixture.whenStable();
    const celular = [abertoAntes, await menuNoCelular.isOpen()];

    TestBed.resetTestingModule();
    await abrir(false);
    await TestBed.inject(Router).navigateByUrl('/rest');
    await fixture.whenStable();
    const desktop = await (await carregador.getHarness(MatSidenavHarness)).isOpen();

    expect(celular).toEqual([true, false]);
    expect(desktop).toBe(true);
  });

  it('deve mostrar a barra, o menu e a pagina da rota', async () => {
    await abrir(false);
    await TestBed.inject(Router).navigateByUrl('/rest');
    await fixture.whenStable();

    const tela = fixture.nativeElement as HTMLElement;

    expect(tela.querySelector('ih-barra-superior .marca')?.textContent).toBe('IntegrationHub');
    expect(tela.querySelector('mat-sidenav ih-menu-lateral')).not.toBeNull();
    expect(tela.querySelector('mat-sidenav-content ih-pagina-falsa')?.textContent).toBe('Página');
  });
});
