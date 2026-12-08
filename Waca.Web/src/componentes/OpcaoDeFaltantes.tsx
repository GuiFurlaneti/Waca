/** Mesma opção na criação e na edição da Waquinha. */
export function OpcaoDeFaltantes({ marcada, aoMudar }: { marcada: boolean; aoMudar: (marcada: boolean) => void }) {
  return (
    <>
      <label className="opcao">
        <input type="checkbox" checked={marcada} onChange={(e) => aoMudar(e.target.checked)} />
        <span>Exibir para todos os pagamentos faltantes</span>
      </label>
      <p className="apoio">Quando marcada, cada participante vê quanto ainda falta de cada pessoa. Valores combinados e pagamentos continuam reservados.</p>
    </>
  );
}
