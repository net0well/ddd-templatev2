import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MatIconHarness } from '@angular/material/icon/testing';
import { MatTooltipHarness } from '@angular/material/tooltip/testing';
import { SeletorTemaComponent } from './seletor-tema.component';

describe('SeletorTemaComponent', () => {
  let fixture: ComponentFixture<SeletorTemaComponent>;

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.style.colorScheme = '';
    fixture = TestBed.createComponent(SeletorTemaComponent);
  });

  it('deve oferecer o tema oposto ao atual', async () => {
    const carregador = TestbedHarnessEnvironment.loader(fixture);
    const botao = await carregador.getHarness(MatButtonHarness.with({ selector: '[aria-label="Trocar tema"]' }));
    const dica = await carregador.getHarness(MatTooltipHarness);
    const icone = await carregador.getHarness(MatIconHarness);

    const noClaro = { icone: await icone.getName(), dica: await lerDica(dica) };
    await botao.click();
    const noEscuro = { icone: await icone.getName(), dica: await lerDica(dica) };

    expect(noClaro).toEqual({ icone: 'dark_mode', dica: 'Usar tema escuro' });
    expect(noEscuro).toEqual({ icone: 'light_mode', dica: 'Usar tema claro' });
  });

  async function lerDica(dica: MatTooltipHarness): Promise<string> {
    await dica.show();
    const texto = await dica.getTooltipText();
    await dica.hide();
    return texto;
  }
});
