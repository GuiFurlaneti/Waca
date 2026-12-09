import { useEffect, useState } from "react";

/** Desmontar um diálogo não devolve o foco sozinho: guarda quem abriu e volta a ele quando o diálogo sai da tela. */
export function useDevolverFoco() {
  // Lido na montagem, antes de o diálogo mover o foco para dentro dele.
  const [anterior] = useState(() => document.activeElement as HTMLElement | null);
  useEffect(
    () => () => {
      window.setTimeout(() => {
        if (document.activeElement === document.body && anterior?.isConnected) anterior.focus();
      });
    },
    [anterior],
  );
}
