package com.francisca.horario

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.BitmapShader
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.LinearGradient
import android.graphics.Matrix
import android.graphics.Paint
import android.graphics.Path
import android.graphics.RectF
import android.graphics.Shader
import android.graphics.Typeface
import android.text.SpannableStringBuilder
import android.text.Spanned
import android.text.style.RelativeSizeSpan
import android.text.style.StyleSpan
import android.util.TypedValue
import android.widget.RemoteViews
import java.io.File
import java.time.LocalDate
import java.time.format.DateTimeFormatter
import kotlin.math.max
import kotlin.math.min

/** Construye la vista del widget. La app reutiliza este mismo código para la vista previa. */
object WidgetRender {
    private const val ALTO_CABECERA_DP = 50
    private const val ALTO_DIAS_DP = 36
    private const val LADO_MAX_PX = 900f
    private val NOMBRES_DIA = listOf("LUN", "MAR", "MIÉ", "JUE", "VIE", "SÁB")
    private val FORMATO = DateTimeFormatter.ofPattern("dd/MM/yy")

    fun construir(
        ctx: Context,
        horario: Horario,
        tema: Tema,
        hoy: LocalDate,
        semanasDesplazadas: Int,
        anchoDp: Int,
        altoDp: Int,
        acciones: ((RemoteViews) -> Unit)? = null,
    ): RemoteViews {
        val pkg = ctx.packageName
        val rv = RemoteViews(pkg, R.layout.widget_horario)
        val lunes = Horario.lunesVisible(hoy).plusWeeks(semanasDesplazadas.toLong())
        val sabado = lunes.plusDays(5)
        val radio = tema.numero("radio", 24)
        val altoCuerpoDp = max(altoDp - ALTO_CABECERA_DP, 60)

        rv.setImageViewBitmap(R.id.fondo_cabecera, panelCabecera(ctx, tema, anchoDp, radio))
        rv.setImageViewBitmap(R.id.fondo_cuerpo, panelCuerpo(ctx, tema, anchoDp, altoCuerpoDp, radio))

        val textoCabecera = tema.color("cabeceraTexto")
        rv.setTextViewText(R.id.titulo, "${horario.titulo} | ${etiquetaSemana(semanasDesplazadas)}")
        rv.setTextViewText(R.id.rango, "${lunes.format(FORMATO)} - ${sabado.format(FORMATO)}")
        for (id in listOf(R.id.titulo, R.id.btn_anterior, R.id.btn_hoy, R.id.btn_siguiente)) {
            rv.setTextColor(id, textoCabecera)
        }
        rv.setTextColor(R.id.rango, conAlfa(textoCabecera, 200))

        val altoFila = (altoCuerpoDp - ALTO_DIAS_DP - radio * 0.4f) / max(horario.franjas.size, 1)
        val tamanoInicial = (altoFila * 0.215f).coerceIn(7f, 13f)
        val tamanoBase = ajustarAPalabraMasLarga(
            ctx, horario, tamanoInicial * tema.numero("escalaTexto", 100) / 100f, anchoDp / 7f,
        )
        // Tope para que la hora siempre quepa en dos líneas dentro de su fila.
        val tamanoHoras = min(tamanoInicial * tema.numero("escalaHoras", 100) / 100f, altoFila / 2.75f)
        val paddingInferior = dp(ctx, radio * 0.4f)
        rv.setViewPadding(R.id.grid, 0, 0, 0, paddingInferior)

        // El launcher reaplica cada actualización sobre la vista existente: sin esto las filas se acumulan.
        rv.removeAllViews(R.id.grid)
        rv.addView(R.id.grid, filaDias(ctx, tema, lunes, hoy, tamanoBase))
        val celdasPorDia = List(6) { horario.celdas(lunes.plusDays(it.toLong())) }
        horario.franjas.forEachIndexed { i, franja ->
            val fila = RemoteViews(pkg, R.layout.widget_fila)
            fila.addView(R.id.fila, celda(ctx, horaQueQuepa(ctx, franja, tamanoHoras, anchoDp / 7f), tema.color("horaTexto"), Color.TRANSPARENT, tamanoHoras, tema.bool("negrita", false)))
            for (dia in 0 until 6) {
                fila.addView(R.id.fila, celdaClase(ctx, tema, celdasPorDia[dia][i], tamanoBase))
            }
            rv.addView(R.id.grid, fila)
        }

        acciones?.invoke(rv)
        return rv
    }

    /** Evita que una palabra larga se corte a la mitad dentro de la columna. */
    private fun ajustarAPalabraMasLarga(ctx: Context, horario: Horario, tamano: Float, anchoColumnaDp: Float): Float {
        val escalaFuente = ctx.resources.configuration.fontScale
        val p = Paint().apply { typeface = Typeface.DEFAULT_BOLD; textSize = tamano * escalaFuente }
        val mayor = horario.asignaturas.values.flatMap { it.nombre.split(" ") }.maxOfOrNull { p.measureText(it) } ?: 0f
        val disponible = anchoColumnaDp - 6f
        return if (mayor > disponible) max(6f, tamano * disponible / mayor) else tamano
    }

    /** Si la hora no cabe en la columna, la parte en dos líneas por el guion. */
    private fun horaQueQuepa(ctx: Context, franja: String, tamano: Float, anchoColumnaDp: Float): String {
        val p = Paint().apply {
            typeface = Typeface.DEFAULT_BOLD
            textSize = tamano * ctx.resources.configuration.fontScale
        }
        return if (p.measureText(franja) > anchoColumnaDp - 4f) franja.replace("-", "-\n") else franja
    }

    private fun filaDias(ctx: Context, tema: Tema, lunes: LocalDate, hoy: LocalDate, tamano: Float): RemoteViews {
        val fila = RemoteViews(ctx.packageName, R.layout.widget_fila_dias)
        val opacidad = alfa(tema.numero("opacidadCabecera", 100))
        fila.setInt(R.id.fila, "setBackgroundColor", conAlfa(tema.color("filaDias"), opacidad))
        val colorTexto = tema.color("filaDiasTexto")
        fila.addView(R.id.fila, celda(ctx, "HORA", colorTexto, Color.TRANSPARENT, tamano, negrita = true))
        NOMBRES_DIA.forEachIndexed { i, nombre ->
            val fecha = lunes.plusDays(i.toLong())
            val esHoy = fecha == hoy && tema.bool("resaltarHoy", true)
            val texto = SpannableStringBuilder("$nombre\n${fecha.dayOfMonth}")
            texto.setSpan(StyleSpan(Typeface.BOLD), 0, nombre.length, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
            fila.addView(
                R.id.fila,
                celda(
                    ctx, texto,
                    if (esHoy) tema.color("hoyTexto") else colorTexto,
                    if (esHoy) tema.color("hoy") else Color.TRANSPARENT,
                    tamano,
                ),
            )
        }
        return fila
    }

    private fun celdaClase(ctx: Context, tema: Tema, a: Asignatura?, tamano: Float): RemoteViews {
        if (a == null) return celda(ctx, "", Color.TRANSPARENT, Color.TRANSPARENT, tamano)
        val mostrarSala = tema.bool("mostrarSala", true) && a.sala.isNotEmpty()
        val texto = SpannableStringBuilder(a.nombre)
        texto.setSpan(StyleSpan(Typeface.BOLD), 0, a.nombre.length, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
        if (mostrarSala) {
            val inicio = texto.length + 1
            texto.append("\n").append(a.sala)
            texto.setSpan(RelativeSizeSpan(0.85f), inicio, texto.length, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
        }
        val fondo = conAlfa(tema.colorDe(a), alfa(tema.numero("opacidadCeldas", 100)))
        return celda(ctx, texto, tema.color("celdaTexto"), fondo, tamano)
    }

    private fun celda(
        ctx: Context,
        texto: CharSequence,
        colorTexto: Int,
        fondo: Int,
        tamano: Float,
        negrita: Boolean = false,
    ): RemoteViews {
        val c = RemoteViews(ctx.packageName, R.layout.widget_celda)
        val contenido = if (negrita) {
            SpannableStringBuilder(texto).also {
                it.setSpan(StyleSpan(Typeface.BOLD), 0, it.length, Spanned.SPAN_EXCLUSIVE_EXCLUSIVE)
            }
        } else texto
        c.setTextViewText(R.id.celda, contenido)
        c.setTextColor(R.id.celda, colorTexto)
        c.setTextViewTextSize(R.id.celda, TypedValue.COMPLEX_UNIT_SP, tamano)
        c.setInt(R.id.celda, "setBackgroundColor", fondo)
        return c
    }

    fun etiquetaSemana(desplazamiento: Int): String = when {
        desplazamiento == 0 -> "Esta semana"
        desplazamiento == 1 -> "Próxima semana"
        desplazamiento == -1 -> "Semana pasada"
        desplazamiento > 1 -> "En $desplazamiento semanas"
        else -> "Hace ${-desplazamiento} semanas"
    }

    private fun panelCabecera(ctx: Context, tema: Tema, anchoDp: Int, radioDp: Int): Bitmap {
        val p = Paint(Paint.ANTI_ALIAS_FLAG)
        p.color = conAlfa(tema.color("cabecera"), alfa(tema.numero("opacidadCabecera", 100)))
        return panel(ctx, anchoDp, ALTO_CABECERA_DP, radioDp, true, p)
    }

    private fun panelCuerpo(ctx: Context, tema: Tema, anchoDp: Int, altoDp: Int, radioDp: Int): Bitmap {
        val escala = escala(ctx, anchoDp, altoDp)
        val w = (dp(ctx, anchoDp.toFloat()) * escala).toInt().coerceAtLeast(1)
        val h = (dp(ctx, altoDp.toFloat()) * escala).toInt().coerceAtLeast(1)
        val a = alfa(tema.numero("opacidadFondo", 100))
        val p = Paint(Paint.ANTI_ALIAS_FLAG or Paint.FILTER_BITMAP_FLAG)
        val imagen = if (tema.texto("tipoFondo") == "imagen") recorte(tema.texto("imagen"), w, h) else null
        when {
            imagen != null -> {
                p.shader = BitmapShader(imagen, Shader.TileMode.CLAMP, Shader.TileMode.CLAMP)
                p.alpha = a
            }
            tema.texto("tipoFondo") == "degradado" -> {
                p.shader = LinearGradient(
                    0f, 0f, w.toFloat(), h.toFloat(),
                    conAlfa(tema.color("fondo"), a), conAlfa(tema.color("fondo2"), a),
                    Shader.TileMode.CLAMP,
                )
            }
            else -> p.color = conAlfa(tema.color("fondo"), a)
        }
        val bmp = panel(ctx, anchoDp, altoDp, radioDp, false, p)
        dibujarFranjaHoras(ctx, tema, bmp, escala, radioDp)
        return bmp
    }

    /** La franja va en el fondo para llegar hasta el borde inferior y seguir la esquina redondeada. */
    private fun dibujarFranjaHoras(ctx: Context, tema: Tema, bmp: Bitmap, escala: Float, radioDp: Int) {
        val a = alfa(tema.numero("opacidadHoras", 0))
        if (a == 0) return
        val w = bmp.width.toFloat()
        val h = bmp.height.toFloat()
        val r = min(dp(ctx, radioDp.toFloat()) * escala, min(w, h) / 2f)
        val cuerpo = Path().apply {
            addRoundRect(RectF(0f, 0f, w, h), floatArrayOf(0f, 0f, 0f, 0f, r, r, r, r), Path.Direction.CW)
        }
        val franja = Path().apply {
            addRect(0f, dp(ctx, ALTO_DIAS_DP.toFloat()) * escala, w / 7f, h, Path.Direction.CW)
        }
        franja.op(cuerpo, Path.Op.INTERSECT)
        val pincel = Paint(Paint.ANTI_ALIAS_FLAG).apply { color = conAlfa(tema.color("filaDias"), a) }
        Canvas(bmp).drawPath(franja, pincel)
    }

    /** Dibuja un panel con las esquinas superiores o inferiores redondeadas. */
    private fun panel(ctx: Context, anchoDp: Int, altoDp: Int, radioDp: Int, arriba: Boolean, p: Paint): Bitmap {
        val escala = escala(ctx, anchoDp, altoDp)
        val w = (dp(ctx, anchoDp.toFloat()) * escala).toInt().coerceAtLeast(1)
        val h = (dp(ctx, altoDp.toFloat()) * escala).toInt().coerceAtLeast(1)
        val r = min(dp(ctx, radioDp.toFloat()) * escala, min(w, h) / 2f)
        val radios = if (arriba) floatArrayOf(r, r, r, r, 0f, 0f, 0f, 0f) else floatArrayOf(0f, 0f, 0f, 0f, r, r, r, r)
        val bmp = Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888)
        val path = Path().apply { addRoundRect(RectF(0f, 0f, w.toFloat(), h.toFloat()), radios, Path.Direction.CW) }
        Canvas(bmp).drawPath(path, p)
        return bmp
    }

    private fun recorte(ruta: String, w: Int, h: Int): Bitmap? {
        if (ruta.isEmpty() || !File(ruta).exists()) return null
        val cruda = BitmapFactory.decodeFile(ruta) ?: return null
        val s = max(w.toFloat() / cruda.width, h.toFloat() / cruda.height)
        val salida = Bitmap.createBitmap(w, h, Bitmap.Config.ARGB_8888)
        val m = Matrix().apply {
            postScale(s, s)
            postTranslate((w - cruda.width * s) / 2f, (h - cruda.height * s) / 2f)
        }
        Canvas(salida).drawBitmap(cruda, m, Paint(Paint.FILTER_BITMAP_FLAG))
        cruda.recycle()
        return salida
    }

    private fun escala(ctx: Context, anchoDp: Int, altoDp: Int): Float {
        val lado = max(dp(ctx, anchoDp.toFloat()), dp(ctx, altoDp.toFloat())).toFloat()
        return min(1f, LADO_MAX_PX / lado)
    }

    private fun dp(ctx: Context, v: Float): Int = (v * ctx.resources.displayMetrics.density).toInt()
    private fun alfa(porcentaje: Int): Int = (porcentaje.coerceIn(0, 100) * 255) / 100
    private fun conAlfa(c: Int, a: Int): Int = (c and 0xFFFFFF) or (a shl 24)
}
