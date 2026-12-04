/** Topo das telas autenticadas: só a marca. Conta, e-mail e saída ficam em Meu Perfil. */
export function Cabecalho() {
  return (
    <header className="topo">
      <a href="#/" aria-label="Waca, início">
        <img className="logo pequeno" src="/waca-horizontal-preta.svg" alt="Waca" />
      </a>
    </header>
  );
}
