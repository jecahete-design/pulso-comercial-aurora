// Pulso Comercial Aurora: comportamiento mínimo en el navegador.
// 1. Tooltip de las gráficas (las franjas llevan data-detalle con "línea|línea").
// 2. Cálculo en vivo de las metas: semanal = diaria × días de la semana y
//    mensual = diaria × días laborales del mes.

document.querySelectorAll(".grafica").forEach((grafica) => {
  const svg = grafica.querySelector("svg");
  const tooltip = grafica.querySelector(".tooltip");
  const guia = svg.querySelector(".guia");
  const ocultar = () => {
    tooltip.classList.add("hidden");
    guia?.setAttribute("visibility", "hidden");
  };
  svg.querySelectorAll("[data-detalle]").forEach((franja) => {
    franja.addEventListener("mouseenter", () => {
      const lineas = franja.dataset.detalle.split("|");
      tooltip.replaceChildren(
        ...lineas.map((texto, i) => {
          const div = document.createElement("div");
          div.textContent = texto;
          div.className = i === 0 ? "font-semibold text-slate-900" : "text-slate-700";
          return div;
        }),
      );
      const caja = svg.viewBox.baseVal;
      const x = Number(franja.dataset.guia ?? Number(franja.getAttribute("x")) + Number(franja.getAttribute("width")));
      const porcentaje = (x / caja.width) * 100;
      tooltip.style.left = porcentaje < 50 ? `${porcentaje + 2}%` : "";
      tooltip.style.right = porcentaje < 50 ? "" : `${100 - porcentaje + 2}%`;
      tooltip.classList.remove("hidden");
      if (guia && franja.dataset.guia) {
        guia.setAttribute("x1", franja.dataset.guia);
        guia.setAttribute("x2", franja.dataset.guia);
        guia.setAttribute("visibility", "visible");
      }
    });
  });
  svg.addEventListener("mouseleave", ocultar);
});

const entero = (n) => n.toLocaleString("es-PA");
const numero = (texto) => {
  const n = Number(texto);
  return texto.trim() === "" || !Number.isFinite(n) || n < 0 ? 0 : n;
};

document.querySelectorAll("table[data-metas]").forEach((tabla) => {
  const semana = Number(tabla.dataset.diasSemana);
  const mes = Number(tabla.dataset.diasMes);
  tabla.querySelectorAll("tbody tr").forEach((fila) => {
    const campo = fila.querySelector("input");
    const base = Number(fila.dataset.general ?? 0);
    const pintar = () => {
      const diaria = base + numero(campo.value);
      const texto = (n) => (diaria === 0 ? "—" : entero(n));
      fila.querySelector("[data-total]")?.replaceChildren(texto(diaria));
      fila.querySelector("[data-semanal]").replaceChildren(texto(diaria * semana));
      fila.querySelector("[data-mensual]").replaceChildren(texto(diaria * mes));
    };
    campo.addEventListener("input", pintar);
    pintar();
  });
});

document.querySelectorAll("[data-ajuste-ventas]").forEach((bloque) => {
  const campo = bloque.querySelector("input");
  const base = Number(bloque.dataset.general ?? 0);
  const salida = bloque.querySelector("[data-total]");
  const pintar = () => {
    const total = base + numero(campo.value);
    salida.textContent = total === 0 ? "Sin meta" : `$${Math.round(total).toLocaleString("es-PA")}`;
  };
  campo.addEventListener("input", pintar);
  pintar();
});

// 3. Registro de actividad: por cada reunión y cada propuesta se abre una
//    línea con el cliente y los servicios. Al bajar la cantidad se quitan
//    las últimas líneas; al subirla se agregan vacías.
document.querySelectorAll("form[data-actividad]").forEach((formulario) => {
  formulario.querySelectorAll("input[data-cantidad]").forEach((cantidad) => {
    const bloque = cantidad.dataset.cantidad && formulario.querySelector(`[data-detalles="${cantidad.dataset.cantidad}"]`);
    if (!bloque) return;
    const lineas = bloque.querySelector("[data-lineas]");
    const plantilla = bloque.querySelector("template[data-plantilla]");
    const maximo = Number(cantidad.max) || 50;
    const sincronizar = () => {
      const n = Math.min(maximo, Math.max(0, Math.floor(Number(cantidad.value) || 0)));
      while (lineas.children.length > n) lineas.lastElementChild.remove();
      while (lineas.children.length < n) {
        const i = lineas.children.length;
        const html = plantilla.innerHTML.replaceAll("__i__", String(i)).replaceAll("__numero__", String(i + 1));
        lineas.insertAdjacentHTML("beforeend", html);
      }
      bloque.classList.toggle("hidden", n === 0);
    };
    cantidad.addEventListener("input", sincronizar);
    sincronizar();
  });

  // Cada línea necesita al menos un servicio marcado.
  const revisarServicios = () => {
    let valido = true;
    formulario.querySelectorAll("[data-lineas] [data-servicios]").forEach((grupo) => {
      const casillas = [...grupo.querySelectorAll('input[type="checkbox"]')];
      if (casillas.length === 0) return;
      const ok = casillas.some((c) => c.checked);
      casillas[0].setCustomValidity(ok ? "" : "Elige al menos un servicio.");
      if (!ok) valido = false;
    });
    return valido;
  };
  formulario.addEventListener("change", (e) => {
    if (e.target.matches('[data-servicios] input[type="checkbox"]')) {
      e.target.closest("[data-servicios]").querySelectorAll("input").forEach((c) => c.setCustomValidity(""));
    }
  });
  formulario.addEventListener("submit", (e) => {
    if (!revisarServicios()) {
      e.preventDefault();
      formulario.reportValidity();
    }
  });
});
