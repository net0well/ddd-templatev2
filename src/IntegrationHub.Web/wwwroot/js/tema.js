// Guarda a preferência de tema por um ano; o servidor lê o cookie na pré-renderização.
window.temaDoIntegrationHub = {
    gravar: (nome, valor) => {
        document.cookie = `${nome}=${valor}; Path=/; Max-Age=31536000; SameSite=Lax; Secure`;
    }
};
