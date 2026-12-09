import { useRef, useState } from "react";
import { criarVaquinha, definirDescricao, definirImagem } from "../api";
import { AvisoAoUsuario, mensagemDe } from "../mensagens";
import { lerComoBase64 } from "./Arquivo";
import { categoria as nomeDaCategoria, SeletorDeCategoria } from "./Categorias";
import { EnvioDeImagem } from "./EnvioDeImagem";
import { moeda, valorEmReais } from "./Formato";
import { OpcaoDeFaltantes } from "./OpcaoDeFaltantes";
import { ModalDeCriacao, type DadosDoGrupo } from "./ModalDeCriacao";
import { CamposDoPlano, faltaConfirmar, PLANO_VAZIO, planoInvalido } from "./PlanoDaWaquinha";

export function NovaWaquinha({ aberto, aoFechar }: { aberto: boolean; aoFechar: () => void }) {
  const [imagem, setImagem] = useState<File | null>(null);
  const [recusa, setRecusa] = useState<string | null>(null);
  const [plano, setPlano] = useState(PLANO_VAZIO);
  // null: acompanha a cota por participante enquanto a pessoa não digitar outra.
  const [minha, setMinha] = useState<string | null>(null);
  const minhaCota = minha ?? plano.cota;
  const [categoria, setCategoria] = useState("");
  const [exibirFaltantes, setExibirFaltantes] = useState(false);
  const chave = useRef<string>(crypto.randomUUID());
  /** Waquinha já criada cuja descrição ou imagem ainda falta enviar. */
  const criada = useRef<string | null>(null);

  function recomecar() {
    criada.current = null;
    chave.current = crypto.randomUUID();
    setImagem(null);
    setRecusa(null);
    setPlano(PLANO_VAZIO);
    setMinha(null);
    setCategoria("");
    setExibirFaltantes(false);
  }

  async function criar(d: DadosDoGrupo) {
    // A mesma chave em um reenvio não cria outra Waquinha; descrição e imagem podem ser repetidas sem efeito duplo.
    criada.current ??= (
      await criarVaquinha(d.nome, d.somenteCriadorRegistra, chave.current, {
        valorProspectado: valorEmReais(plano.meta) ?? "",
        cotaPorParticipante: valorEmReais(plano.cota) ?? "",
        minhaCota: valorEmReais(minhaCota) ?? "",
        categoria,
        exibirFaltantes,
      })
    ).id;
    const id = criada.current;
    try {
      if (d.descricao) await definirDescricao(id, d.descricao);
      if (imagem) await definirImagem(id, await lerComoBase64(imagem));
    } catch (falha) {
      throw new AvisoAoUsuario(`A Vaquinha foi criada, mas a descrição ou a imagem não foi enviada. ${mensagemDe(falha)} Toque em "Criar Vaquinha" para tentar o envio de novo.`);
    }
    recomecar();
    window.location.hash = `#/vaquinhas/${id}`;
  }

  return (
    <ModalDeCriacao
      aberto={aberto}
      titulo="Nova Vaquinha"
      exemplo="Ex.: Viagem da turma"
      confirmar="Criar Vaquinha"
      bloqueado={planoInvalido(plano) || faltaConfirmar(plano) || !valorEmReais(minhaCota) || !categoria}
      aoFechar={() => {
        if (criada.current) recomecar();
        aoFechar();
      }}
      aoCriar={criar}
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
      resumo={[
        ["Categoria", nomeDaCategoria(categoria).nome],
        ["Valor estimado", valorEmReais(plano.meta) ? moeda(valorEmReais(plano.meta)!) : "Não informado"],
        ["Cota por participante", valorEmReais(plano.cota) ? moeda(valorEmReais(plano.cota)!) : "Não informada"],
        ["Minha cota", valorEmReais(minhaCota) ? moeda(valorEmReais(minhaCota)!) : "Não informada"],
        ["Pagamentos faltantes", exibirFaltantes ? "Visíveis para todos" : "Só para administradores"],
        ["Imagem", imagem?.name ?? "Sem imagem"],
      ]}
    >
      <CamposDoPlano id="nova" plano={plano} aoMudar={setPlano} />
      <label htmlFor="nova-minha-cota">Minha cota (R$)</label>
      <input id="nova-minha-cota" inputMode="decimal" autoComplete="off" placeholder="Ex.: 120,00" value={minhaCota} onChange={(e) => setMinha(e.target.value)} />
      <p className="apoio">Você entra como participante desta Vaquinha com este valor.</p>
      {valorEmReais(minhaCota) === null && <p className="erro">Use um valor positivo em reais, como 1.200,50.</p>}
      <SeletorDeCategoria compacto valor={categoria} aoMudar={setCategoria} />
      <OpcaoDeFaltantes marcada={exibirFaltantes} aoMudar={setExibirFaltantes} />
    </ModalDeCriacao>
  );
}
