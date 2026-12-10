// O jsdom não tem matchMedia. Nos testes, o sistema está no tema claro e a janela tem largura de desktop; o teste que
// precisa de outro cenário troca o matchMedia.
Object.defineProperty(window, 'matchMedia', {
  configurable: true,
  writable: true,
  value: (media: string): MediaQueryList => ({
    matches: false,
    media,
    onchange: null,
    addListener: () => undefined,
    removeListener: () => undefined,
    addEventListener: () => undefined,
    removeEventListener: () => undefined,
    dispatchEvent: () => false,
  }),
});
