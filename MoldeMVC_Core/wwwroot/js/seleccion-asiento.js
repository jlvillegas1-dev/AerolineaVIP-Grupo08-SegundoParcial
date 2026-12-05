$(function () {
    var datos = $("#datosSeleccion");

    if (datos.length === 0) {
        return;
    }

    var cantidad = Number(datos.attr("data-cantidad"));
    var tramos = [];
    var nombres = [];
    var seleccion = {};
    var tramoActivo = 1;
    var pasajeroActivo = 1;

    $("#pestanasTramos button").each(function () {
        tramos.push(Number($(this).attr("data-tramo")));
    });

    datos.find(".dato-pasajero").each(function () {
        nombres.push($(this).attr("data-nombre"));
    });

    datos.find(".dato-asiento").each(function () {
        seleccion[$(this).attr("data-clave")] = $(this).attr("data-codigo");
    });

    function botonAsiento(tramo, codigo) {
        return $('.mapa-seleccion[data-tramo="' + tramo + '"] .asiento[data-codigo="' + codigo + '"]');
    }

    function duenioAsiento(tramo, codigo) {
        var duenio = 0;

        $.each(seleccion, function (clave, valor) {
            var partes = clave.split("-");

            if (Number(partes[0]) === Number(tramo) && valor === codigo) {
                duenio = Number(partes[1]);
            }
        });

        return duenio;
    }

    $.each(Object.keys(seleccion), function (indice, clave) {
        var partes = clave.split("-");
        var boton = botonAsiento(partes[0], seleccion[clave]);

        if (Number(partes[0]) > tramos.length || Number(partes[1]) > cantidad || boton.length === 0 || boton.attr("data-estado") !== "disponible") {
            delete seleccion[clave];
        }
    });

    function mostrarAviso(texto) {
        $("#avisoSeleccion").text(texto).toggleClass("d-none", !texto);
    }

    function siguientePasajeroSinAsiento(tramo) {
        var libre = 0;

        $.each(nombres, function (indice) {
            if (libre === 0 && !seleccion[tramo + "-" + (indice + 1)]) {
                libre = indice + 1;
            }
        });

        return libre === 0 ? pasajeroActivo : libre;
    }

    function pintar() {
        $(".mapa-seleccion .asiento").each(function () {
            var boton = $(this);

            if (boton.attr("data-estado") !== "disponible") {
                return;
            }

            var duenio = duenioAsiento(boton.closest(".mapa-seleccion").attr("data-tramo"), boton.attr("data-codigo"));
            boton.toggleClass("asiento-seleccionado", duenio > 0);
            boton.attr("aria-pressed", duenio > 0 ? "true" : "false");
            boton.find(".asiento-estado").text(duenio > 0 ? "Pasajero " + duenio : "Disponible");
        });

        var cuerpo = $("#tablaSeleccion tbody");
        var completos = true;
        cuerpo.empty();

        $.each(nombres, function (indice, nombre) {
            var pasajero = indice + 1;
            var fila = $("<tr></tr>").css("cursor", "pointer").attr("data-pasajero", pasajero);
            var celdaNombre = $("<td></td>").text(nombre + (pasajero === pasajeroActivo ? " (activo)" : ""));

            if (pasajero === pasajeroActivo) {
                fila.addClass("table-active");
                celdaNombre.addClass("fw-bold");
            }

            fila.append(celdaNombre);

            $.each(tramos, function (posicion, tramo) {
                var codigo = seleccion[tramo + "-" + pasajero];

                if (!codigo) {
                    completos = false;
                }

                fila.append($("<td></td>").text(codigo ? codigo + " · ventanilla" : "—"));
            });

            fila.on("click", function () {
                pasajeroActivo = Number($(this).attr("data-pasajero"));
                mostrarAviso("");
                pintar();
            });

            cuerpo.append(fila);
        });

        $("#btnContinuar").prop("disabled", !completos);
    }

    $(".mapa-seleccion .asiento").on("click", function () {
        var boton = $(this);

        if (boton.prop("disabled")) {
            return;
        }

        var tramo = Number(boton.closest(".mapa-seleccion").attr("data-tramo"));
        var codigo = boton.attr("data-codigo");
        var duenio = duenioAsiento(tramo, codigo);
        var anuncio = $("#anuncioSeleccion");

        if (duenio > 0 && duenio !== pasajeroActivo) {
            mostrarAviso("El asiento " + codigo + " ya está seleccionado para el Pasajero " + duenio + ". Elija otro asiento.");
            return;
        }

        var clave = tramo + "-" + pasajeroActivo;

        if (seleccion[clave] === codigo) {
            delete seleccion[clave];
            anuncio.text("Se quitó el asiento " + codigo + " del Pasajero " + pasajeroActivo + ".");
        } else {
            seleccion[clave] = codigo;
            anuncio.text("Asiento " + codigo + " seleccionado para Pasajero " + pasajeroActivo + ".");
            pasajeroActivo = siguientePasajeroSinAsiento(tramo);
        }

        mostrarAviso("");
        pintar();
    });

    $("#pestanasTramos button").each(function () {
        var pestana = this;

        pestana.addEventListener("shown.bs.tab", function () {
            tramoActivo = Number(pestana.getAttribute("data-tramo"));
            pasajeroActivo = siguientePasajeroSinAsiento(tramoActivo);
            mostrarAviso("");
            pintar();
        });
    });

    $("#btnQuitarSeleccion").on("click", function () {
        delete seleccion[tramoActivo + "-" + pasajeroActivo];
        pintar();
    });

    $("#formAsientos").on("submit", function (evento) {
        var campos = $("#camposAsientos");
        var falta = "";
        campos.empty();

        $.each(tramos, function (posicion, tramo) {
            $.each(nombres, function (indice) {
                var pasajero = indice + 1;
                var codigo = seleccion[tramo + "-" + pasajero];

                if (!codigo) {
                    if (falta === "") {
                        falta = "Falta asignar asiento al Pasajero " + pasajero + " en el tramo " + tramo + ".";
                    }
                    return;
                }

                campos.append($("<input />").attr({ type: "hidden", name: "asientosElegidos", value: botonAsiento(tramo, codigo).attr("data-numero") }));
            });
        });

        if (falta !== "") {
            evento.preventDefault();
            mostrarAviso(falta);
            return;
        }

        $("#btnContinuar").prop("disabled", true).text("Comprobando disponibilidad…");
    });

    pintar();
});
