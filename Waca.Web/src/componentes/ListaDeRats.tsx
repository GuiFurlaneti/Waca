import { Icone } from "./Icone";
import { useEffect, useState } from "react";
import { criarRats, listarConvitesDeRats, responderConviteDeRats } from "../api";
import { mensagemDe } from "../mensagens";
import { ModalDeCriacao } from "./ModalDeCriacao";
import { moeda } from "./Formato";

export function SaldoDoRats({ saldo }: { saldo: string }) {
  const v = Number(saldo);
  if (v > 0) return <span className="em-dia"><Icone nome="arrow-up" /> A receber {moeda(saldo)}</span>;
  if (v < 0) return <span className="devendo"><Icone nome="arrow-down" /> Deve {moeda(String(-v))}</span>;
  return <span className="apoio">Zerado</span>;
}

/** Convites de Rats recebidos pela pessoa. */
export function ConvitesDeRats({ aoMudar }: { aoMudar: () => void }) {
  const [itens, setItens] = useState<{ id: string; nomeDoRats: string }[]>([]);
  const [erro, setErro] = useState<string | null>(null);
  const carregar = () =>
    listarConvitesDeRats()
      .then(setItens)
      .catch((f) => setErro(mensagemDe(f)));

  useEffect(() => {
    void carregar();
  }, []);

  async function responder(id: string, aceitar: boolean) {
    try {
      await responderConviteDeRats(id, aceitar);
    } catch (f) {
      setErro(mensagemDe(f));
    }
    await carregar();
    aoMudar();
  }

  if (itens.length === 0 && !erro) return null;
  return (
    <section className="secao destaque" aria-label="Convites de Rats">
      <h2>Convites de Rats</h2>
      {erro && <p className="erro">{erro}</p>}
      <ul className="lista">
        {itens.map((c) => (
          <li key={c.id} className="item convite">
            <strong>{c.nomeDoRats}</strong>
            <span className="apoio">Ao aceitar, você vê os saldos e despesas do grupo.</span>
            <div className="acoes">
              <button className="principal pequeno" onClick={() => void responder(c.id, true)}>
                Aceitar
              </button>
              <button className="secundario" onClick={() => void responder(c.id, false)}>
                Recusar
              </button>
            </div>
          </li>
        ))}
      </ul>
    </section>
  );
}

/** Criação de Rats, no mesmo modal usado pela Waquinha. */
export function NovoRats({ aberto, aoFechar }: { aberto: boolean; aoFechar: () => void }) {
  return (
    <ModalDeCriacao
      aberto={aberto}
      titulo="Novo Rats"
      exemplo="Ex.: Rolê de sexta"
      confirmar="Criar Rats"
      aoFechar={aoFechar}
      aoCriar={async (d) => {
        const id = await criarRats(d.nome, d.descricao, d.somenteCriadorRegistra);
        window.location.hash = `#/rats/${id}`;
      }}
    />
  );
}
