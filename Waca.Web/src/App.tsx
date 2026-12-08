import { useEffect, useState } from "react";
import { ErroDaApi, EVENTO_SESSAO_EXPIRADA, eu, obterPerfil } from "./api";
import { NavegacaoInferior, type Secao } from "./componentes/NavegacaoInferior";
import { BoasVindas } from "./telas/BoasVindas";
import { Inicio } from "./telas/Inicio";
import { MeuPerfil } from "./telas/MeuPerfil";
import { DetalheDaVaquinha } from "./telas/DetalheDaVaquinha";
import { DetalheDoRats } from "./telas/DetalheDoRats";
import { Entrada } from "./telas/Entrada";
import { TrocarSenha } from "./telas/TrocarSenha";
import { Waquinhas } from "./telas/Waquinhas";
import { Acertos } from "./telas/Acertos";
import { ConviteRecebidoPorLink } from "./telas/ConviteRecebidoPorLink";
import { MinhaParticipacao } from "./telas/MinhaParticipacao";
import { NaoEncontrada } from "./telas/NaoEncontrada";

/** Guarda o link aberto antes do login, para voltar a ele depois de entrar. */
const CONVITE_PENDENTE = "waca:convite";

type Sessao = { pessoaId: string; email: string; administrador: boolean; trocarSenha: boolean } | null | "carregando";
type Rota = { tipo: "inicio" } | { tipo: "entrar" } | { tipo: "perfil" } | { tipo: "waquinhas" } | { tipo: "acertos"; abrir?: string } | { tipo: "vaquinha"; id: string } | { tipo: "rats"; id: string } | { tipo: "participacao"; id: string } | { tipo: "convite"; token: string } | { tipo: "desconhecida" };

/** Rotas por hash: "#/" Home, "#/entrar", "#/waquinhas", "#/perfil", "#/vaquinhas/<id>" (organizador) e "#/participo/<id>". */
function lerRota(): Rota {
  const hash = window.location.hash;
  if (hash === "" || hash === "#" || hash === "#/") return { tipo: "inicio" };
  if (hash === "#/entrar") return { tipo: "entrar" };
  if (hash === "#/perfil" || hash === "#/conta") return { tipo: "perfil" };
  if (hash === "#/waquinhas") return { tipo: "waquinhas" };
  if (hash === "#/acertos") return { tipo: "acertos" };
  const acerto = /^#\/acertos\/([0-9a-fA-F-]{36})$/.exec(hash)?.[1];
  if (acerto) return { tipo: "acertos", abrir: acerto };
  const token = /^#\/convite\/([A-Za-z0-9_-]{20,100})$/.exec(hash)?.[1];
  if (token) return { tipo: "convite", token };
  const id = /^#\/vaquinhas\/([0-9a-fA-F-]{36})$/.exec(hash)?.[1];
  if (id) return { tipo: "vaquinha", id };
  const rats = /^#\/rats\/([0-9a-fA-F-]{36})$/.exec(hash)?.[1];
  if (rats) return { tipo: "rats", id: rats };
  const participacao = /^#\/participo\/([0-9a-fA-F-]{36})$/.exec(hash)?.[1];
  return participacao ? { tipo: "participacao", id: participacao } : { tipo: "desconhecida" };
}

function useRota(): Rota {
  const [rota, setRota] = useState(lerRota);
  useEffect(() => {
    const aoMudar = () => setRota(lerRota());
    window.addEventListener("hashchange", aoMudar);
    return () => window.removeEventListener("hashchange", aoMudar);
  }, []);
  return rota;
}

export function App() {
  const [sessao, setSessao] = useState<Sessao>("carregando");
  const [falha, setFalha] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const rota = useRota();

  useEffect(() => {
    if (sessao === null && rota.tipo === "convite") {
      sessionStorage.setItem(CONVITE_PENDENTE, rota.token);
      window.location.hash = "#/entrar";
    }
    // Já autenticado e na tela do convite: não há mais o que guardar.
    if (sessao && sessao !== "carregando" && rota.tipo === "convite") sessionStorage.removeItem(CONVITE_PENDENTE);
  }, [sessao, rota]);

  async function verificar() {
    try {
      setFalha(null);
      setSessao(await eu());
    } catch (erro) {
      setFalha(
        erro instanceof ErroDaApi && erro.status === 429
          ? "Muitas requisições em pouco tempo. Aguarde um minuto e tente de novo."
          : "Verifique se a API está em execução.",
      );
    }
  }

  useEffect(() => {
    void verificar();
  }, []);

  // A escolha de tema acompanha a conta: ao entrar, vale a que foi salva em qualquer aparelho.
  const conta = sessao && sessao !== "carregando" && !sessao.trocarSenha ? sessao.pessoaId : null;
  useEffect(() => {
    if (!conta) return;
    obterPerfil()
      .then((p) => p.tema && window.wacaTema.definir(p.tema))
      // Sem resposta, continua o tema deste aparelho; as telas mostram os próprios erros.
      .catch(() => {});
  }, [conta]);

  // Uma ação autenticada recebeu 401: a sessão terminou. Volta para a entrada com um aviso.
  useEffect(() => {
    const aoExpirar = () => {
      setAviso("Sua sessão terminou. Entre novamente para continuar.");
      window.location.hash = "#/entrar";
      setSessao(null);
    };
    window.addEventListener(EVENTO_SESSAO_EXPIRADA, aoExpirar);
    return () => window.removeEventListener(EVENTO_SESSAO_EXPIRADA, aoExpirar);
  }, []);

  if (falha)
    return (
      <main className="pagina">
        <h1>Não foi possível conectar</h1>
        <p className="apoio">{falha}</p>
        <button className="principal" onClick={() => void verificar()}>
          Tentar de novo
        </button>
      </main>
    );
  if (sessao === "carregando")
    return (
      <main className="pagina" aria-busy="true">
        <p className="apoio">Carregando…</p>
      </main>
    );

  if (!sessao) {
    if (rota.tipo === "entrar")
      return (
        <>
          {aviso && (
            <p className="dica faixa" role="status">
              {aviso}
            </p>
          )}
          <Entrada
            aoEntrar={() => {
              setAviso(null);
              // Só muda de tela depois de confirmar a sessão; antes disso o convite pareceria aberto sem login.
              void verificar().then(() => {
                const convite = sessionStorage.getItem(CONVITE_PENDENTE);
                window.location.hash = convite ? `#/convite/${convite}` : "#/";
              });
            }}
          />
        </>
      );
    return <BoasVindas aviso={aviso} />;
  }

  const aoSair = () => {
    setAviso(null);
    window.location.hash = "";
    setSessao(null);
  };
  if (sessao.trocarSenha)
    return (
      <TrocarSenha
        aoTrocar={() => {
          setAviso("Senha alterada. Entre novamente com a nova senha.");
          window.location.hash = "#/entrar";
          setSessao(null);
        }}
        aoSair={aoSair}
      />
    );

  const email = sessao.email;
  const comNavegacao = (secao: Secao, tela: React.ReactNode) => (
    <div className="com-navegacao">
      {tela}
      <NavegacaoInferior atual={secao} />
    </div>
  );
  switch (rota.tipo) {
    case "perfil":
      return comNavegacao("perfil", <MeuPerfil aoSair={aoSair} administrador={sessao.administrador} />);
    case "waquinhas":
      return comNavegacao("waquinhas", <Waquinhas />);
    case "acertos":
      return comNavegacao("acertos", <Acertos abrir={rota.abrir} />);
    case "convite":
      return comNavegacao("waquinhas", <ConviteRecebidoPorLink key={rota.token} token={rota.token} />);
    case "rats":
      return comNavegacao("waquinhas", <DetalheDoRats key={rota.id} id={rota.id} />);
    case "participacao":
      return comNavegacao("waquinhas", <MinhaParticipacao key={rota.id} id={rota.id} />);
    case "vaquinha":
      return comNavegacao("waquinhas", <DetalheDaVaquinha key={rota.id} id={rota.id} />);
    case "inicio":
    case "entrar":
      return comNavegacao("inicio", <Inicio email={email} />);
    default:
      return <NaoEncontrada />;
  }
}
