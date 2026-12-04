import { useRef, useState } from "react";
import { criarVaquinha, definirDescricao, definirImagem } from "../api";
import { lerComoBase64 } from "./Arquivo";
import { EnvioDeImagem } from "./EnvioDeImagem";
import { ModalDeCriacao, type DadosDoGrupo } from "./ModalDeCriacao";

export function NovaWaquinha({ aberto, aoFechar }: { aberto: boolean; aoFechar: () => void }) {
  const [imagem, setImagem] = useState<File | null>(null);
  const [recusa, setRecusa] = useState<string | null>(null);
  const chave = useRef<string>(crypto.randomUUID());

  async function criar(d: DadosDoGrupo) {
    // A mesma chave em um reenvio não cria outra Waquinha; descrição e imagem podem ser repetidas sem efeito duplo.
    const nova = await criarVaquinha(d.nome, d.somenteCriadorRegistra, chave.current);
    if (d.descricao) await definirDescricao(nova.id, d.descricao);
    if (imagem) await definirImagem(nova.id, await lerComoBase64(imagem));
    chave.current = crypto.randomUUID();
    setImagem(null);
    window.location.hash = `#/vaquinhas/${nova.id}`;
  }

  return (
    <ModalDeCriacao aberto={aberto} titulo="Nova Waquinha" exemplo="Ex.: Viagem da turma" confirmar="Criar Waquinha" aoFechar={aoFechar} aoCriar={criar}>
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
    </ModalDeCriacao>
  );
}
