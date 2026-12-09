import { useState } from "react";
import { Modal } from "../componentes/Modal";
import { Icone, IconeAcertos, IconeDoTipo } from "../componentes/Icone";
import { Ilustracao, MODOS, type Modo } from "../componentes/Modos";
import { PEDIDO_DE_ACESSO } from "./Entrada";

/** Um exemplo cotidiano por modo; nada aqui promete transferência ou confirmação automática. */
const EXEMPLOS: Record<Modo, string> = {
  waquinha: "Juntar para uma viagem",
  rats: "Dividir a conta de uma pizza",
  acertos: "Acompanhar uma compra parcelada",
};

const EXPLICACOES: Record<Modo, string> = {
  waquinha: "A turma combina quanto cada pessoa vai dar para a viagem. A Vaquinha reúne o que foi combinado, quanto já entrou e quanto falta.",
  rats: "Uma pessoa adianta a pizza e o grupo divide a despesa. O Rateio mostra a parte de cada pessoa e a situação de quem adiantou.",
  acertos: "Uma compra com um amigo ficou em parcelas. Em Acertos, você consulta vencimentos, histórico e quanto ainda falta.",
};

/** Tela inicial pública, antes do login. */
export function BoasVindas({ aviso }: { aviso?: string | null }) {
  const [explicando, setExplicando] = useState<Modo | null>(null);
  return (
    <main className="pagina estreita publica">
      <img className="logo" src="/waca-horizontal-preta.svg" alt="Waca" />
      {aviso && (
        <p className="dica" role="status">
          {aviso}
        </p>
      )}
      <section className="publica-destaque" aria-labelledby="publica-titulo">
        <h1 id="publica-titulo">Mais momentos, menos contas.</h1>
        <p>Junte para um plano, divida despesas e acompanhe o que você tem a pagar ou a receber.</p>
        <Ilustracao nome="CHAR-04-familia-waca" largura={640} altura={351} />
      </section>
      <ul className="publica-modos">
        {(Object.keys(MODOS) as Modo[]).map((modo) => (
          <li key={modo}>
            <button type="button" className={modo} aria-haspopup="dialog" onClick={() => setExplicando(modo)}>
              {modo === "acertos" ? <IconeAcertos /> : <IconeDoTipo tipo={modo} />}
              <span>
                <strong>
                  {MODOS[modo].titulo} · {MODOS[modo].verbo}
                </strong>
                <small>{EXEMPLOS[modo]}</small>
              </span>
              <Icone nome="chevron-right" />
            </button>
          </li>
        ))}
      </ul>
      {explicando && (
        <Modal titulo={`${MODOS[explicando].titulo} · ${MODOS[explicando].verbo}`} aoFechar={() => setExplicando(null)}>
          <p>{EXPLICACOES[explicando]}</p>
        </Modal>
      )}
      <a className="botao principal" href="#/entrar">
        Entrar
      </a>
      <a className="pedir-acesso" href={PEDIDO_DE_ACESSO} target="_blank" rel="noopener noreferrer">
        <Icone nome="whatsapp" /> Pedir acesso pelo WhatsApp
      </a>
      <p className="apoio centro">Acesso antecipado e fechado: entre com o CPF e a senha que o administrador cadastrou.</p>
    </main>
  );
}
