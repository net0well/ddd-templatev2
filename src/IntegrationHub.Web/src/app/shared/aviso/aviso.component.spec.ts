import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AvisoComponent, TipoAvisoLinha } from './aviso.component';

@Component({
  imports: [AvisoComponent],
  template: `<ih-aviso [tipo]="tipo()">Texto do aviso</ih-aviso>`,
})
class TelaComAvisoComponent {
  readonly tipo = signal<TipoAvisoLinha>('erro');
}

describe('AvisoComponent', () => {
  it('deve mostrar o texto como alerta com o icone e a cor do tipo', async () => {
    const fixture = TestBed.createComponent(TelaComAvisoComponent);
    await fixture.whenStable();
    const aviso = (fixture.nativeElement as HTMLElement).querySelector('ih-aviso') as HTMLElement;
    const comErro = { classe: aviso.className, icone: aviso.querySelector('mat-icon')?.textContent };

    fixture.componentInstance.tipo.set('atencao');
    await fixture.whenStable();

    expect(aviso.getAttribute('role')).toBe('alert');
    expect(aviso.querySelector('span')?.textContent).toBe('Texto do aviso');
    expect(comErro).toEqual({ classe: 'aviso-erro', icone: 'error_outline' });
    expect({ classe: aviso.className, icone: aviso.querySelector('mat-icon')?.textContent }).toEqual({
      classe: 'aviso-atencao',
      icone: 'report_problem',
    });
  });
});
