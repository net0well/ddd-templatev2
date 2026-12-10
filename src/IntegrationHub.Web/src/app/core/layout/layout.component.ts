import { BreakpointObserver, Breakpoints } from '@angular/cdk/layout';
import { Component, inject, linkedSignal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatSidenav, MatSidenavContainer, MatSidenavContent } from '@angular/material/sidenav';
import { RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { BarraSuperiorComponent } from './barra-superior.component';
import { MenuLateralComponent } from './menu-lateral.component';

@Component({
  imports: [BarraSuperiorComponent, MatSidenav, MatSidenavContainer, MatSidenavContent, MenuLateralComponent, RouterOutlet],
  selector: 'ih-layout',
  styleUrl: './layout.component.scss',
  templateUrl: './layout.component.html',
})
export class LayoutComponent {
  // Abaixo de 960 px (celular e tablet), o menu fica por cima da página e começa fechado.
  protected readonly celular = toSignal(
    inject(BreakpointObserver)
      .observe([Breakpoints.XSmall, Breakpoints.Small])
      .pipe(map((largura) => largura.matches)),
    { requireSync: true },
  );

  // Volta ao padrão da largura quando ela muda; o botão de menu troca na hora.
  protected readonly menuAberto = linkedSignal(() => !this.celular());
}
