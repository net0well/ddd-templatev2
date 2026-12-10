import { DOCUMENT, Service, computed, inject, signal } from '@angular/core';

export type Tema = 'claro' | 'escuro';

// A mesma chave que a página de erro do servidor lê.
const chave = 'integrationhub.tema';

// Sem escolha guardada, o <html> fica com o color-scheme "light dark" do CSS, que segue o sistema. Com escolha, o
// color-scheme do <html> passa a ser o dela.
@Service()
export class TemaService {
  private readonly documento = inject(DOCUMENT);
  private readonly sistemaEscuro = this.documento.defaultView?.matchMedia('(prefers-color-scheme: dark)');
  private readonly sistema = signal<Tema>(this.sistemaEscuro?.matches ? 'escuro' : 'claro');
  private readonly escolha = signal(this.lerEscolha());

  readonly tema = computed(() => this.escolha() ?? this.sistema());

  constructor() {
    this.sistemaEscuro?.addEventListener('change', (evento) => this.sistema.set(evento.matches ? 'escuro' : 'claro'));
    const escolha = this.escolha();
    if (escolha) this.aplicar(escolha);
  }

  alternar(): void {
    const tema: Tema = this.tema() === 'escuro' ? 'claro' : 'escuro';
    this.escolha.set(tema);
    this.aplicar(tema);
    this.guardar(tema);
  }

  private aplicar(tema: Tema): void {
    this.documento.documentElement.style.colorScheme = tema === 'escuro' ? 'dark' : 'light';
  }

  // Sem acesso ao armazenamento do navegador, a escolha vale só até recarregar a página.
  private lerEscolha(): Tema | null {
    try {
      const tema = this.documento.defaultView?.localStorage.getItem(chave);
      return tema === 'claro' || tema === 'escuro' ? tema : null;
    } catch {
      return null;
    }
  }

  private guardar(tema: Tema): void {
    try {
      this.documento.defaultView?.localStorage.setItem(chave, tema);
    } catch {
      // A troca já valeu na tela.
    }
  }
}
