import { useEffect, useState } from "react";
import { obterParticipacao, type VisaoDoParticipante } from "../api";
import { mensagemDe } from "../mensagens";
import { BotaoInfo } from "./BotaoInfo";
import { dataCurta, moeda } from "./Formato";

const centavos = (valor: string) => Math.round(Number(valor) * 100);
const reais = (c: number) => moeda((c / 100).toFixed(2));

/**
 * Situação da própria cota: quanto é, quanto já foi pago, quanto falta e o percentual quitado. Vem do servidor a cada
 * mudança de `versao`. Quem organiza sem ter cota (Waquinhas antigas) não vê a seção.
 */
export function MinhaCota({ vaquinhaId, versao }: { vaquinhaId: string; versao: number }) {
  const [visao, setVisao] = useState<VisaoDoParticipante | null>(null);
  const [erro, setErro] = useState<string | null>(null);

  useEffect(() => {
    setErro(null);
    obterParticipacao(vaquinhaId)
      .then(setVisao)
      .catch((f) => setErro(mensagemDe(f)));
  }, [vaquinhaId, versao]);

  if (erro)
    return (
      <p className="erro" role="alert">
        {erro}
      </p>
    );
  if (!visao) return null;

  const cota = centavos(visao.minhaCota);
  const pago = centavos(visao.meuPago);
  const falta = Math.max(cota - pago, 0);
  const excedente = Math.max(pago - cota, 0);
  // Arredonda para baixo: 100% só aparece quando não falta nada.
  const percentual = cota > 0 ? Math.floor((pago * 100) / cota) : 0;

  return (
    <section className="secao" aria-labelledby="minha-cota">
      <div className="titulo-com-info">
        <h2 id="minha-cota">Minha cota</h2>
        <BotaoInfo rotulo="O que é a cota?" texto="Cota é o valor que você combinou de pagar nesta Waquinha. O que falta é a cota menos os seus pagamentos confirmados. Só o organizador pode alterá-la." />
      </div>
      <dl className="resumo-cota">
        <div>
          <dt>Minha cota</dt>
          <dd>{reais(cota)}</dd>
        </div>
        <div>
          <dt>Já paguei</dt>
          <dd>{reais(pago)}</dd>
        </div>
        <div>
          <dt>Falta pagar</dt>
          <dd>{reais(falta)}</dd>
        </div>
        <div>
          <dt>Quitado</dt>
          <dd>{percentual}%</dd>
        </div>
      </dl>
      <progress className="barra-cota" max={100} value={Math.min(percentual, 100)} aria-label="Percentual quitado da minha cota" />
      {excedente > 0 && (
        <p className="dica" role="status">
          Pago a mais: {reais(excedente)}
        </p>
      )}
      <p className="apoio">Você participa desde {dataCurta(visao.ativadaEm)}.</p>
    </section>
  );
}
