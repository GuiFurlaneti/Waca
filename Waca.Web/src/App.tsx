import { useEffect, useState } from "react";
import { ErroDaApi, EVENTO_SESSAO_EXPIRADA, eu, listarConvitesDeRats, listarConvitesRecebidos, listarAcertos, listarGrupos, obterPerfil, salvarPrimeiroAcesso } from "./api";
import { NavegacaoInferior, type Secao } from "./componentes/NavegacaoInferior";
import { BoasVindas } from "./telas/BoasVindas";
import { Inicio } from "./telas/Inicio";
import { MeuPerfil } from "./telas/MeuPerfil";
import { DetalheDaVaquinha } from "./telas/DetalheDaVaquinha";
import { DetalheDoRats } from "./telas/DetalheDoRats";
import { Entrada } from "./telas/Entrada";
import { ConfirmarEmail, ConfirmeSeuEmail, CriarConta, guardarTokenDoLink, RecuperarAcesso, RedefinirSenha, versaoDoLink } from "./telas/ContaPublica";
import { TrocarSenha } from "./telas/TrocarSenha";
import { Waquinhas } from "./telas/Waquinhas";
import { Acertos } from "./telas/Acertos";
import { ConviteRecebidoPorLink } from "./telas/ConviteRecebidoPorLink";
import { MinhaParticipacao } from "./telas/MinhaParticipacao";
import { NaoEncontrada } from "./telas/NaoEncontrada";
import { Painel } from "./telas/Painel";
import { PrimeiraExperiencia } from "./telas/PrimeiraExperiencia";

/** Guarda o link aberto antes do login, para voltar a ele depois de entrar. */
const CONVITE_PENDENTE = "waca:convite";

type Sessao = { pessoaId: string; email: string; administrador: boolean; trocarSenha: boolean } | null | "carregando";
type Rota = { tipo: "inicio" } | { tipo: "entrar" } | { tipo: "perfil"; avisos?: boolean } | { tipo: "painel" } | { tipo: "waquinhas"; criar?: "waquinha" | "rats" } | { tipo: "acertos"; abrir?: string } | { tipo: "vaquinha"; id: string } | { tipo: "rats"; id: string } | { tipo: "participacao"; id: string } | { tipo: "convite"; token: string } | { tipo: ContaPublica } | { tipo: "desconhecida" };

/** Telas públicas do ciclo da conta (cadastro, confirmação e recuperação de senha). */
type ContaPublica = "criar-conta" | "confirme-seu-email" | "confirmar-email" | "esqueci-minha-senha" | "redefinir-senha";
const SO_SEM_SESSAO: string[] = ["criar-conta", "confirme-seu-email", "esqueci-minha-senha"];

/** Rotas por hash: "#/" Home, "#/entrar", "#/waquinhas", "#/perfil", "#/vaquinhas/<id>" (organizador) e "#/participo/<id>". */
function lerRota(): Rota {
  const hash = window.location.hash;
  if (hash === "" || hash === "#" || hash === "#/") return { tipo: "inicio" };
  if (hash === "#/entrar") return { tipo: "entrar" };
  if (hash === "#/criar-conta" || hash === "#/confirme-seu-email" || hash === "#/esqueci-minha-senha") return { tipo: hash.slice(2) as ContaPublica };
  // Links dos e-mails: o token é guardado em memória e sai do endereço (e do histórico) na hora.
  const link = /^#\/(confirmar-email|redefinir-senha)(?:\?token=([A-Za-z0-9_-]{1,100}))?$/.exec(hash);
  if (link) {
    if (link[2]) {
      guardarTokenDoLink(link[2]);
      window.history.replaceState(null, "", `${window.location.pathname}#/${link[1]}`);
    }
    return { tipo: link[1] as ContaPublica };
  }
  if (hash === "#/perfil" || hash === "#/conta") return { tipo: "perfil" };
  if (hash === "#/perfil/notificacoes") return { tipo: "perfil", avisos: true };
  if (hash === "#/painel") return { tipo: "painel" };
  if (hash === "#/waquinhas") return { tipo: "waquinhas" };
  const criar = /^#\/waquinhas\/criar\/(waquinha|rats)$/.exec(hash)?.[1];
  if (criar) return { tipo: "waquinhas", criar: criar as "waquinha" | "rats" };
  if (hash === "#/acertos") return { tipo: "acertos" };
  if (hash === "#/acertos/novo") return { tipo: "acertos", abrir: "novo" };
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
  // A primeira experiência também é da conta. "verificando" segura o Início até saber se ela cabe.
  const [primeira, setPrimeira] = useState<"verificando" | "boas-vindas" | "escolha" | null>("verificando");
  useEffect(() => {
    setPrimeira("verificando");
    if (!conta) return;
    let atual = true;
    void (async () => {
      try {
        const p = await obterPerfil();
        if (p.tema) window.wacaTema.definir(p.tema);
        if (p.primeiroAcesso === "em_andamento") return atual && setPrimeira("escolha");
        if (p.primeiroAcesso !== null) return atual && setPrimeira(null);
        const [grupos, acertos, quitados, convites, convitesDeRats] = await Promise.all([
          listarGrupos({ busca: "", ordenacao: "recentes", pagina: 1, tamanho: 5 }),
          listarAcertos("todos", 1, 10),
          // Quem só tem acertos quitados também já usa o app.
          listarAcertos("baixados", 1, 10),
          listarConvitesRecebidos(),
          listarConvitesDeRats(),
        ]);
        const usa = grupos.total + acertos.total + quitados.total > 0;
        if (!usa && convites.length === 0 && convitesDeRats.length === 0) return atual && setPrimeira("boas-vindas");
        // Quem já usa o app não é interrompido.
        if (usa) await salvarPrimeiroAcesso("concluido");
        if (atual) setPrimeira(null);
      } catch {
        // Sem resposta, segue para o app; as telas mostram os próprios erros.
        if (atual) setPrimeira(null);
      }
    })();
    return () => {
      atual = false;
    };
  }, [conta]);

  // Com sessão ativa, o endereço de entrada vira o do Início: a tela e o endereço dizem a mesma coisa.
  useEffect(() => {
    if (conta && rota.tipo === "entrar" && window.location.hash === "#/entrar") window.location.replace("#/");
  }, [conta, rota]);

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

  if (sessao && SO_SEM_SESSAO.includes(rota.tipo)) {
    window.location.replace("#/");
    return null;
  }
  switch (rota.tipo) {
    case "criar-conta":
      return <CriarConta />;
    case "confirme-seu-email":
      return <ConfirmeSeuEmail />;
    case "confirmar-email":
      return <ConfirmarEmail key={versaoDoLink()} />;
    case "esqueci-minha-senha":
      return <RecuperarAcesso />;
    case "redefinir-senha":
      return <RedefinirSenha key={versaoDoLink()} />;
  }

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
            comConvite={sessionStorage.getItem(CONVITE_PENDENTE) !== null}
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

  // Só o Início cede lugar: quem chega por convite ou por outro endereço vai direto ao destino.
  if (rota.tipo === "inicio" || rota.tipo === "entrar") {
    if (primeira === "verificando")
      return (
        <main className="pagina" aria-busy="true">
          <p className="apoio">Carregando…</p>
        </main>
      );
    if (primeira)
      return (
        <PrimeiraExperiencia
          passo={primeira}
          aoMudarPasso={(passo) => {
            setPrimeira(passo);
            // A falha ao gravar não impede de continuar; no pior caso, a tela volta no próximo acesso.
            if (passo === "escolha") void salvarPrimeiroAcesso("em_andamento").catch(() => {});
          }}
          aoEncerrar={(estado, destino) => {
            setPrimeira(null);
            void salvarPrimeiroAcesso(estado).catch(() => {});
            window.location.hash = destino;
          }}
        />
      );
  }

  const comNavegacao = (secao: Secao, tela: React.ReactNode) => (
    <div className="com-navegacao">
      {tela}
      <NavegacaoInferior atual={secao} administrador={sessao.administrador} />
    </div>
  );
  switch (rota.tipo) {
    case "perfil":
      return comNavegacao("perfil", <MeuPerfil aoSair={aoSair} abrirAvisos={rota.avisos} />);
    case "painel":
      return sessao.administrador ? comNavegacao("painel", <Painel />) : <NaoEncontrada />;
    case "waquinhas":
      return comNavegacao("waquinhas", <Waquinhas criar={rota.criar} />);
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
      return comNavegacao("inicio", <Inicio />);
    default:
      return <NaoEncontrada />;
  }
}
