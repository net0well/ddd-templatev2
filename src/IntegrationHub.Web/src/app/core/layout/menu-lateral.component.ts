import { Component, computed, inject } from '@angular/core';
import { MatIcon } from '@angular/material/icon';
import { MatListItem, MatListItemIcon, MatListItemTitle, MatListSubheaderCssMatStyler, MatNavList } from '@angular/material/list';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { SessaoService } from '../sessao/sessao.service';
import { itensMenu } from './regras/itens-menu';

@Component({
  imports: [
    MatIcon,
    MatListItem,
    MatListItemIcon,
    MatListItemTitle,
    MatListSubheaderCssMatStyler,
    MatNavList,
    RouterLink,
    RouterLinkActive,
  ],
  selector: 'ih-menu-lateral',
  styleUrl: './menu-lateral.component.scss',
  templateUrl: './menu-lateral.component.html',
})
export class MenuLateralComponent {
  private readonly sessaoService = inject(SessaoService);

  protected readonly secoes = computed(() =>
    itensMenu(this.sessaoService.temPapel('hub.admin'), this.sessaoService.sessao().links),
  );
}
