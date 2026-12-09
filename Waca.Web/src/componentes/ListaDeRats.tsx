import { Icone } from "./Icone";
import { useEffect, useRef, useState } from "react";
import { criarRats, editarGrupo, listarConvitesDeRats, responderConviteDeRats } from "../api";
import { AvisoAoUsuario, mensagemDe } from "../mensagens";
import { lerComoBase64 } from "./Arquivo";
import { EnvioDeImagem } from "./EnvioDeImagem";
import { ModalDeCriacao } from "./ModalDeCriacao";
import { moeda } from "./Formato";

export function SaldoDoRats({ saldo }: { saldo: string }) {
  const v = Number(saldo);
  if (v > 0) return <span className="em-dia"><Icone nome="arrow-up" /> A receber {moeda(saldo)}</span>;
  if (v < 0) return <span className="devendo"><Icone nome="arrow-down" /> Saldo devedor {moeda(String(-v))}</span>;
  return <span className="apoio">Saldo zerado</span>;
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
    <section className="secao destaque" aria-label="Convites de Rateio">
      <h2>Convites de Rateio</h2>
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
  const [imagem, setImagem] = useState<File | null>(null);
  const [recusa, setRecusa] = useState<string | null>(null);
  /** Rats já criado cuja imagem ainda falta enviar: tentar de novo não cria outro. */
  const criado = useRef<string | null>(null);

  function recomecar() {
    criado.current = null;
    setImagem(null);
    setRecusa(null);
  }

  return (
    <ModalDeCriacao
      aberto={aberto}
      titulo="Novo Rateio"
      exemplo="Ex.: Rolê de sexta"
      confirmar="Criar Rateio"
      resumo={[["Imagem", imagem?.name ?? "Sem imagem"]]}
      aoFechar={() => {
        if (criado.current) recomecar();
        aoFechar();
      }}
      aoCriar={async (d) => {
        criado.current ??= await criarRats(d.nome, d.descricao, d.somenteCriadorRegistra);
        const id = criado.current;
        if (imagem) {
          try {
            await editarGrupo("rats", id, { nome: d.nome, descricao: d.descricao, imagem: await lerComoBase64(imagem), removerImagem: false });
          } catch (falha) {
            throw new AvisoAoUsuario(`O Rateio foi criado, mas a imagem não foi enviada. ${mensagemDe(falha)} Toque em "Criar Rateio" para tentar o envio de novo.`);
          }
        }
        recomecar();
        window.location.hash = `#/rats/${id}`;
      }}
      notaDaPermissao="No Rateio, pagamento é a despesa que alguém pagou pelo grupo."
      opcionais={
        <>
          <span className="rotulo">Imagem (opcional)</span>
          <EnvioDeImagem
            rotulo={imagem ? imagem.name : "Escolher imagem"}
            aoEscolher={(arquivo) => {
              setRecusa(null);
              setImagem(arquivo);
            }}
            aoRecusar={setRecusa}
          />
          {recusa && <p className="erro">{recusa}</p>}
        </>
      }
    />
  );
}
