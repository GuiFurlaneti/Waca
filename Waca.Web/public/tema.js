// Carregado antes da página para o tema certo valer desde o primeiro desenho (a política de segurança não permite
// script embutido no HTML). A escolha fica neste aparelho e também no perfil, no servidor.
(function () {
  var CHAVE = "waca:tema";
  var escuroDoSistema = window.matchMedia("(prefers-color-scheme: dark)");
  var escolha = "automatico";
  try {
    escolha = localStorage.getItem(CHAVE) || escolha;
  } catch (e) {
    // Sem armazenamento local, vale o tema do sistema.
  }

  function aplicar() {
    var tema = escolha === "claro" || escolha === "escuro" ? escolha : escuroDoSistema.matches ? "escuro" : "claro";
    document.documentElement.setAttribute("data-tema", tema);
    var cor = document.querySelector('meta[name="theme-color"]');
    if (cor) cor.setAttribute("content", tema === "escuro" ? "#1a221e" : "#ffffff");
  }

  window.wacaTema = {
    escolha: function () {
      return escolha;
    },
    definir: function (nova) {
      escolha = nova;
      try {
        localStorage.setItem(CHAVE, nova);
      } catch (e) {
        // Continua valendo até fechar a página.
      }
      aplicar();
    },
  };

  escuroDoSistema.addEventListener("change", aplicar);
  aplicar();
})();
