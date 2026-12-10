import { Component } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatIcon } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { CartaoAvisoComponent } from '../../../shared/cartao-aviso/cartao-aviso.component';

@Component({
  imports: [CartaoAvisoComponent, MatButton, MatIcon, RouterLink],
  selector: 'ih-nao-encontrada',
  styleUrl: './nao-encontrada.component.scss',
  templateUrl: './nao-encontrada.component.html',
})
export class NaoEncontradaComponent {}
