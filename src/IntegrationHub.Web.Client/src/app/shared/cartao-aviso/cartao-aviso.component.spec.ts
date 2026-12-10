import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { CartaoAvisoComponent, TipoAviso } from './cartao-aviso.component';

@Component({
  imports: [CartaoAvisoComponent],
  template: `<ih-cartao-aviso [tipo]="tipo()"><p class="texto">Texto do aviso</p></ih-cartao-aviso>`,
})
class PaginaComAvisoComponent {
  readonly tipo = signal<TipoAviso>('erro');
}

describe('CartaoAvisoComponent', () => {
  it('deve mostrar o conteudo com a cor do tipo', async () => {
    const fixture = TestBed.createComponent(PaginaComAvisoComponent);
    await fixture.whenStable();
    const tela = fixture.nativeElement as HTMLElement;
    const comErro = Array.from(tela.querySelector('ih-cartao-aviso section')?.classList ?? []);

    fixture.componentInstance.tipo.set('atencao');
    await fixture.whenStable();

    expect(comErro).toEqual(['painel', 'painel-aviso', 'painel-aviso-erro']);
    expect(Array.from(tela.querySelector('ih-cartao-aviso section')?.classList ?? [])).toEqual([
      'painel',
      'painel-aviso',
      'painel-aviso-atencao',
    ]);
    expect(tela.querySelector('ih-cartao-aviso .painel-corpo .texto')?.textContent).toBe('Texto do aviso');
  });
});
