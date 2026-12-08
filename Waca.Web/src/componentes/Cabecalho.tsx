import { useEffect, useState } from "react";
import { EVENTO_PERFIL_ALTERADO, obterPerfil, urlDaFoto, type Perfil } from "../api";
import { Icone } from "./Icone";
import { Sino } from "./Notificacoes";

/** Primeira letra do primeiro e do último nome. */
function iniciais(nome: string): string {
  const partes = nome.trim().split(/\s+/);
  const ultima = partes.length > 1 ? partes[partes.length - 1].charAt(0) : "";
  return (partes[0].charAt(0) + ultima).toUpperCase();
}

/** Topo das telas autenticadas: marca e atalho para o perfil. Conta, e-mail e saída ficam em Meu Perfil. */
export function Cabecalho() {
  const [perfil, setPerfil] = useState<Perfil | null>(null);
  const [versao, setVersao] = useState(() => Date.now());

  useEffect(() => {
    // Sem perfil (falha ou carregando) o atalho continua com o ícone de pessoa.
    obterPerfil()
      .then(setPerfil)
      .catch(() => setPerfil(null));
  }, [versao]);

  useEffect(() => {
    const alterado = () => setVersao(Date.now());
    window.addEventListener(EVENTO_PERFIL_ALTERADO, alterado);
    return () => window.removeEventListener(EVENTO_PERFIL_ALTERADO, alterado);
  }, []);

  const nome = perfil?.apelido || perfil?.nome;

  return (
    <header className="topo">
      <a className="marca" href="#/" aria-label="Waca, início">
        <img src="/marca/waca.png" alt="" width={188} height={64} />
      </a>
      <Sino />
      <a className="atalho-perfil" href="#/perfil" aria-label="Meu perfil">
        {perfil?.temFoto ? <img src={urlDaFoto(versao)} alt="" /> : nome?.trim() ? <span aria-hidden="true">{iniciais(nome)}</span> : <Icone nome="person" />}
      </a>
    </header>
  );
}
