import { Icone } from "../componentes/Icone";
import { useEffect, useState } from "react";
import { obterHistoricoDaVaquinha, obterVaquinha, type Vaquinha } from "../api";
import { Cabecalho } from "../componentes/Cabecalho";
import { AreaSecundaria } from "../componentes/AreaSecundaria";
import { CabecalhoDoGrupo } from "../componentes/CabecalhoDoGrupo";
import { Recolhivel } from "../componentes/Recolhivel";
import { Pendencias } from "../componentes/Pendencias";
import { MembrosDoGrupo } from "../componentes/Grupo";
import { BotaoRegistrarPagamento, Pagamentos } from "../componentes/Pagamentos";
import { Historico } from "../componentes/Historico";
import { Participantes } from "../componentes/Participantes";
import { MinhaCota } from "../componentes/MinhaCota";
import { mensagemDe } from "../mensagens";

const formatarData = (iso: string) =>
  new Intl.DateTimeFormat("pt-BR", { dateStyle: "long", timeStyle: "short" }).format(new Date(iso));

type Estado = { tipo: "carregando" } | { tipo: "ok"; vaquinha: Vaquinha } | { tipo: "inexistente" } | { tipo: "erro"; texto: string };

export function DetalheDaVaquinha({ id }: { id: string }) {
  const [estado, setEstado] = useState<Estado>({ tipo: "carregando" });
  // Muda quando algo que afeta totais e histórico muda (por exemplo, a cota de alguém).
  const [versao, setVersao] = useState(0);
  // Só o botão do topo remonta a lista de pagamentos; mudanças feitas nela não podem perder página e filtros.
  const [doTopo, setDoTopo] = useState(0);
  // Muda quando alguém sai ou uma pendência é decidida: as listas do grupo precisam recarregar.
  const [grupo, setGrupo] = useState(0);
  const recarregarGrupo = () => {
    setGrupo((g) => g + 1);
    setVersao((v) => v + 1);
  };

  async function carregar() {
    setEstado({ tipo: "carregando" });
    try {
      const vaquinha = await obterVaquinha(id);
      setEstado(vaquinha ? { tipo: "ok", vaquinha } : { tipo: "inexistente" });
    } catch (falha) {
      setEstado({ tipo: "erro", texto: mensagemDe(falha) });
    }
  }

  useEffect(() => {
    void carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [id]);

  return (
    <main className="pagina">
      <Cabecalho />
      <p className="voltar">
        <a href="#/waquinhas"><Icone nome="chevron-left" /> Grupos</a>
      </p>

      {estado.tipo === "carregando" && (
        <p className="apoio" aria-busy="true">
          Carregando…
        </p>
      )}

      {estado.tipo === "inexistente" && (
        <>
          <h1>Vaquinha não encontrada</h1>
          <p className="apoio">Ela não existe ou você não tem acesso a ela.</p>
        </>
      )}

      {estado.tipo === "erro" && (
        <div role="alert">
          <p className="erro">{estado.texto}</p>
          <button className="secundario" onClick={() => void carregar()}>
            Tentar de novo
          </button>
        </div>
      )}

      {estado.tipo === "ok" && (
        <>
          <CabecalhoDoGrupo tipo="waquinha" id={id} versao={versao} aoEditar={recarregarGrupo} />
          <MinhaCota
            vaquinhaId={id}
            versao={versao}
            acao={
              <BotaoRegistrarPagamento vaquinhaId={id} versao={versao} aoRegistrar={() => {
                setVersao((v) => v + 1);
                setDoTopo((v) => v + 1);
              }} />
            }
            aoEntrar={() => {
              recarregarGrupo();
              setDoTopo((v) => v + 1);
            }}
          />

          <Pendencias key={`pendencias-${grupo}`} tipo="waquinha" grupoId={id} aoMudar={recarregarGrupo} />

          <MembrosDoGrupo key={`membros-${grupo}`} id={id} versao={versao} aoMudar={recarregarGrupo} />

          <Recolhivel titulo="Pagamentos" icone="cash-coin">
            <Pagamentos key={`pagamentos-${doTopo}`} vaquinhaId={id} aoMudar={() => setVersao((v) => v + 1)} />
          </Recolhivel>
          <Recolhivel
            titulo="Contribuições"
            icone="pie-chart"
            explicacao="Contribuição é o valor que cada participante combinou de pagar nesta Vaquinha, e pode ser diferente de uma pessoa para outra. Ela é definida no convite e você pode alterá-la em Editar grupo, sem baixar do que a pessoa já pagou. Cada participante vê apenas a própria."
          >
            <Participantes key={`cotas-${versao}`} vaquinhaId={id} />
          </Recolhivel>
          <Recolhivel titulo="Histórico" icone="clock-history">
            <Historico key={`historico-${versao}`} buscar={(pagina) => obterHistoricoDaVaquinha(id, pagina)} doOrganizador />
          </Recolhivel>

          <p className="apoio">Criada em {formatarData(estado.vaquinha.criadaEm)}</p>
          <AreaSecundaria key={`area-${versao}`} tipo="waquinha" grupoId={id} />
        </>
      )}
    </main>
  );
}
