import { Icone } from "../componentes/Icone";
import { useEffect, useState } from "react";
import { obterMeuHistorico, obterParticipacao, type VisaoDoParticipante } from "../api";
import { BotaoInfo } from "../componentes/BotaoInfo";
import { Cabecalho } from "../componentes/Cabecalho";
import { dataCurta, moeda } from "../componentes/Formato";
import { MembrosDoGrupo } from "../componentes/Grupo";
import { CabecalhoDoGrupo } from "../componentes/CabecalhoDoGrupo";
import { Recolhivel } from "../componentes/Recolhivel";
import { Historico } from "../componentes/Historico";
import { BotaoRegistrarPagamento, Pagamentos } from "../componentes/Pagamentos";
import { mensagemDe } from "../mensagens";

type Estado = { tipo: "carregando" } | { tipo: "ok"; visao: VisaoDoParticipante } | { tipo: "inexistente" } | { tipo: "erro"; texto: string };

/**
 * Vaquinha vista por quem participa (DEC-018): a própria cota, o total combinado do grupo e só os nomes de quem
 * participa. Nada de valores, e-mails ou pagamentos de outras pessoas, que o servidor nem envia.
 */
export function MinhaParticipacao({ id }: { id: string }) {
  const [estado, setEstado] = useState<Estado>({ tipo: "carregando" });

  // Muda após um pagamento ou edição: cabeçalho, pagamentos e histórico recarregam.
  const [versao, setVersao] = useState(0);
  // Só o botão do topo remonta a lista de pagamentos; mudanças feitas nela não podem perder página e filtros.
  const [doTopo, setDoTopo] = useState(0);

  async function carregar() {
    setEstado({ tipo: "carregando" });
    try {
      const visao = await obterParticipacao(id);
      setEstado(visao ? { tipo: "ok", visao } : { tipo: "inexistente" });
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
        <a href="#/waquinhas"><Icone nome="arrow-left" /> Waquinhas</a>
      </p>

      {estado.tipo === "carregando" && (
        <p className="apoio" aria-busy="true">
          Carregando…
        </p>
      )}
      {estado.tipo === "inexistente" && (
        <>
          <h1>Vaquinha não encontrada</h1>
          <p className="apoio">Ela não existe ou você não participa dela.</p>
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
          <CabecalhoDoGrupo tipo="waquinha" id={id} versao={versao} aoEditar={() => setVersao((v) => v + 1)}>
            <BotaoRegistrarPagamento vaquinhaId={id} versao={versao} aoRegistrar={() => {
              setVersao((v) => v + 1);
              setDoTopo((v) => v + 1);
            }} />
          </CabecalhoDoGrupo>

          <section className="secao" aria-labelledby="minha-cota">
            <div className="titulo-com-info">
              <h2 id="minha-cota">Minha cota</h2>
              <BotaoInfo rotulo="O que é a cota?" texto="Cota é o valor que você combinou de pagar nesta Waquinha. O que falta é a cota menos os pagamentos já confirmados. Só o organizador pode alterá-la." />
            </div>
            <div className="resumo">
              <span className="valor grande">{moeda(estado.visao.minhaCota)}</span>
              <span className="apoio">Só você e o organizador veem este valor. Você participa desde {dataCurta(estado.visao.ativadaEm)}.</span>
            </div>
          </section>

          <MembrosDoGrupo id={id} aoMudar={() => void carregar()} />

          <Recolhivel titulo="Pagamentos" icone="cash-coin">
            <Pagamentos key={`pagamentos-${doTopo}`} vaquinhaId={id} aoMudar={() => setVersao((v) => v + 1)} />
          </Recolhivel>
          <Recolhivel titulo="Meu histórico" icone="clock-history">
            <Historico key={`historico-${versao}`} buscar={(pagina) => obterMeuHistorico(id, pagina)} doOrganizador={false} />
          </Recolhivel>
        </>
      )}
    </main>
  );
}
