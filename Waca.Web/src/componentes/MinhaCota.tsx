import { useEffect, useState } from "react";
import { entrarComMinhaCota, obterCabecalho, obterParticipacao, type VisaoDoParticipante } from "../api";
import { mensagemDe } from "../mensagens";
import { BotaoInfo } from "./BotaoInfo";
import { dataCurta, moeda, valorEmReais } from "./Formato";
import { Barra, Valor } from "./Movimento";

const centavos = (valor: string) => Math.round(Number(valor) * 100);
const reais = (c: number) => moeda((c / 100).toFixed(2));

/**
 * Situação da própria cota: quanto é, quanto já foi pago, quanto falta e o percentual quitado. Vem do servidor a cada
 * mudança de `versao`. Quem organiza sem ter cota (Waquinhas antigas) pode entrar por aqui, quando há `aoEntrar`.
 */
export function MinhaCota({ vaquinhaId, versao, aoEntrar, acao }: { vaquinhaId: string; versao: number; aoEntrar?: () => void; acao?: React.ReactNode }) {
  // undefined: carregando; null: não participa.
  const [visao, setVisao] = useState<VisaoDoParticipante | null | undefined>(undefined);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    setErro(null);
    obterParticipacao(vaquinhaId)
      .then(setVisao)
      .catch((f) => setErro(mensagemDe(f)));
  }, [vaquinhaId, versao]);

  // A ação continua disponível mesmo sem contribuição própria (administrador que registra por outra pessoa).
  if (erro)
    return (
      <>
        <p className="erro" role="alert">
          {erro}
        </p>
        {acao}
      </>
    );
  if (!visao)
    return (
      <>
        {visao === null && aoEntrar && <EntrarNaWaquinha vaquinhaId={vaquinhaId} aoEntrar={aoEntrar} />}
        {acao}
      </>
    );

  const cota = centavos(visao.minhaCota);
  const pago = centavos(visao.meuPago);
  const falta = Math.max(cota - pago, 0);
  const excedente = Math.max(pago - cota, 0);
  // Arredonda para baixo: 100% só aparece quando não falta nada.
  const percentual = cota > 0 ? Math.floor((pago * 100) / cota) : 0;

  return (
    <section className="contribuicao" aria-labelledby="minha-cota">
      <div className="contribuicao-topo">
        <div className="titulo-com-info">
          <h2 id="minha-cota">Minha contribuição</h2>
          <BotaoInfo rotulo="O que é a contribuição?" texto="É o valor que você combinou de pagar nesta Vaquinha. O que falta é esse valor menos os seus pagamentos confirmados. Só um administrador pode alterá-lo." />
        </div>
        <span className={falta === 0 ? "selo-situacao quitado" : "selo-situacao pendente"}>{falta === 0 ? "Quitada" : "Em andamento"}</span>
      </div>
      <p className="contribuicao-cota">
        <span>Valor combinado</span>
        <strong>{reais(cota)}</strong>
      </p>
      <div className="detalhe-totais">
        <p>
          <span>Já contribuí</span>
          <strong>
            <Valor chave={`pago-${vaquinhaId}`} texto={reais(pago)} />
          </strong>
        </p>
        <p>
          <span>Falta contribuir</span>
          <strong>{reais(falta)}</strong>
        </p>
      </div>
      <Barra chave={`cota-${vaquinhaId}`} className="barra-cota" valor={Math.min(percentual, 100)} rotulo="Percentual quitado da minha contribuição" />
      <p className="contribuicao-linha">
        <span>{percentual}% da sua contribuição</span>
        <span>Desde {dataCurta(visao.ativadaEm)}</span>
      </p>
      {excedente > 0 && (
        <p className="dica" role="status">
          Pago a mais: {reais(excedente)}
        </p>
      )}
      {acao}
    </section>
  );
}

function EntrarNaWaquinha({ vaquinhaId, aoEntrar }: { vaquinhaId: string; aoEntrar: () => void }) {
  const [aberto, setAberto] = useState(false);
  const [cota, setCota] = useState("");
  const [erro, setErro] = useState<string | null>(null);
  const [ocupado, setOcupado] = useState(false);

  function abrir() {
    setAberto(true);
    // Sugere a cota por participante, se houver; a pessoa pode trocar.
    obterCabecalho("waquinha", vaquinhaId)
      .then((c) => setCota((atual) => atual || (c.cotaPorParticipante?.replace(".", ",") ?? "")))
      .catch(() => {});
  }

  async function enviar(e: React.FormEvent) {
    e.preventDefault();
    setErro(null);
    setOcupado(true);
    try {
      await entrarComMinhaCota(vaquinhaId, valorEmReais(cota)!);
      aoEntrar();
    } catch (f) {
      setErro(mensagemDe(f));
      setOcupado(false);
    }
  }

  return (
    <section className="secao" aria-labelledby="minha-cota">
      <h2 id="minha-cota">Minha contribuição</h2>
      <p className="apoio">Você criou esta Vaquinha, mas ainda não definiu a sua contribuição.</p>
      {!aberto ? (
        <button type="button" className="secundario" onClick={abrir}>
          Definir minha contribuição
        </button>
      ) : (
        <form noValidate onSubmit={enviar}>
          <label htmlFor="entrar-cota">Minha contribuição (R$)</label>
          <input id="entrar-cota" inputMode="decimal" autoComplete="off" placeholder="Ex.: 120,00" value={cota} onChange={(e) => setCota(e.target.value)} />
          <p className="apoio">Esse valor entra no total combinado e passa a contar no que você tem a pagar.</p>
          {valorEmReais(cota) === null && <p className="erro">Use um valor positivo em reais, como 1.200,50.</p>}
          {erro && (
            <p className="erro" role="alert">
              {erro}
            </p>
          )}
          <button className="principal" disabled={ocupado || !valorEmReais(cota)}>
            {ocupado ? "Salvando…" : "Confirmar"}
          </button>
          <button type="button" className="secundario" onClick={() => setAberto(false)}>
            Cancelar
          </button>
        </form>
      )}
    </section>
  );
}
