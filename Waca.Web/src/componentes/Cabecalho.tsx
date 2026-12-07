import { Icone, IconeWaquinha } from "./Icone";

/** Topo das telas autenticadas: marca e atalho para o perfil. Conta, e-mail e saída ficam em Meu Perfil. */
export function Cabecalho() {
  return (
    <header className="topo">
      <a className="marca" href="#/" aria-label="Waca, início">
        <IconeWaquinha />
        <span>Waca</span>
      </a>
      <a className="atalho-perfil" href="#/perfil" aria-label="Meu perfil">
        <Icone nome="person" />
      </a>
    </header>
  );
}
