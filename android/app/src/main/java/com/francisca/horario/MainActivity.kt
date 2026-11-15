package com.francisca.horario

import android.app.Activity
import android.app.AlertDialog
import android.appwidget.AppWidgetManager
import android.content.ComponentName
import android.content.Intent
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Bundle
import android.text.Editable
import android.text.TextWatcher
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.widget.Button
import android.widget.CheckBox
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.HorizontalScrollView
import android.widget.LinearLayout
import android.widget.RadioButton
import android.widget.RadioGroup
import android.widget.ScrollView
import android.widget.SeekBar
import android.widget.TextView
import android.widget.Toast
import org.json.JSONObject
import java.io.File
import java.time.LocalDate

class MainActivity : Activity() {

    private lateinit var tema: Tema
    private lateinit var previa: FrameLayout
    private lateinit var contenido: LinearLayout
    private var altoPreviaDp = 300

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        tema = Tema.actual(this)

        val raiz = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setBackgroundColor(COLOR_PAGINA) }
        raiz.setOnApplyWindowInsetsListener { v, insets ->
            val b = insets.getInsets(WindowInsets.Type.systemBars())
            v.setPadding(b.left, b.top, b.right, b.bottom)
            insets
        }

        previa = FrameLayout(this)
        raiz.addView(previa, LinearLayout.LayoutParams(-1, dp(altoPreviaDp)).apply { setMargins(dp(12), dp(12), dp(12), dp(8)) })

        contenido = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(16), 0, dp(16), dp(24)) }
        raiz.addView(ScrollView(this).apply { addView(contenido) }, LinearLayout.LayoutParams(-1, 0, 1f))
        setContentView(raiz)
        window.insetsController?.setSystemBarsAppearance(
            WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS,
            WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS,
        )
        construirOpciones()
        refrescarPrevia()
    }

    private fun construirOpciones() {
        contenido.removeAllViews()

        contenido.addView(Button(this).apply {
            text = "Añadir widget a la pantalla de inicio"
            setOnClickListener { fijarWidget() }
        })

        seccion("Temas")
        val filaTemas = LinearLayout(this)
        Tema.presets(this).forEach { p ->
            filaTemas.addView(TextView(this).apply {
                text = p.getString("nombre")
                gravity = Gravity.CENTER
                setPadding(dp(16), dp(10), dp(16), dp(10))
                setTextColor(Horario.colorSeguro(p.getString("cabeceraTexto"), Color.WHITE))
                background = GradientDrawable().apply {
                    cornerRadius = dp(18).toFloat()
                    setColor(Horario.colorSeguro(p.getString("cabecera"), Color.DKGRAY))
                }
                setOnClickListener {
                    tema = Tema.aplicarPreset(tema, p)
                    guardar()
                    construirOpciones()
                }
            }, LinearLayout.LayoutParams(-2, -2).apply { marginEnd = dp(8) })
        }
        contenido.addView(HorizontalScrollView(this).apply { isHorizontalScrollBarEnabled = false; addView(filaTemas) })

        seccion("Colores")
        filaColor("Cabecera", "cabecera")
        filaColor("Texto de cabecera", "cabeceraTexto")
        filaColor("Fila de días", "filaDias")
        filaColor("Texto de días", "filaDiasTexto")
        filaColor("Día de hoy", "hoy")
        filaColor("Texto del día de hoy", "hoyTexto")
        filaColor("Texto de horas", "horaTexto")
        filaColor("Texto de bloques", "celdaTexto")

        seccion("Colores por asignatura")
        Horario.cargar(this).asignaturas.values.forEach { a ->
            filaSwatch(a.nombre, tema.colorDe(a)) { hex ->
                tema.ponerColorAsignatura(a.id, hex)
                guardar()
            }
        }

        seccion("Fondo")
        val grupo = RadioGroup(this).apply { orientation = RadioGroup.HORIZONTAL }
        val tipos = listOf("solido" to "Sólido", "degradado" to "Degradado", "imagen" to "Imagen")
        tipos.forEachIndexed { i, (clave, nombre) ->
            grupo.addView(RadioButton(this).apply { id = i + 1; text = nombre; isChecked = tema.texto("tipoFondo") == clave })
        }
        grupo.setOnCheckedChangeListener { _, id ->
            tema.json.put("tipoFondo", tipos[id - 1].first)
            guardar()
            if (tipos[id - 1].first == "imagen" && tema.texto("imagen").isEmpty()) elegirImagen()
        }
        contenido.addView(grupo)
        filaColor("Color de fondo", "fondo")
        filaColor("Segundo color (degradado)", "fondo2")
        contenido.addView(Button(this).apply { text = "Elegir imagen de fondo"; setOnClickListener { elegirImagen() } })

        seccion("Transparencia y forma")
        deslizador("Opacidad del fondo", "opacidadFondo", 0, 100, "%")
        deslizador("Opacidad de cabecera", "opacidadCabecera", 0, 100, "%")
        deslizador("Opacidad de bloques de clases", "opacidadCeldas", 0, 100, "%")
        deslizador("Opacidad de la franja de horas", "opacidadHoras", 0, 100, "%", 0)
        deslizador("Esquinas redondeadas", "radio", 0, 40, " dp")
        deslizador("Tamaño del texto (clases y días)", "escalaTexto", 70, 150, "%")
        deslizador("Tamaño de las horas", "escalaHoras", 70, 200, "%", 100)

        seccion("Mostrar")
        casilla("Horas en negrita", "negrita", false)
        casilla("Sala de cada bloque", "mostrarSala")
        casilla("Resaltar el día de hoy", "resaltarHoy")

        seccion("Horario (JSON)")
        contenido.addView(Button(this).apply { text = "Importar horario.json"; setOnClickListener { elegirJson() } })
        contenido.addView(Button(this).apply {
            text = "Restaurar horario original"
            setOnClickListener {
                Horario.archivoPropio(this@MainActivity).delete()
                guardar()
                construirOpciones()
                Toast.makeText(this@MainActivity, "Horario original restaurado", Toast.LENGTH_SHORT).show()
            }
        })
    }

    private fun seccion(titulo: String) {
        contenido.addView(TextView(this).apply {
            text = titulo
            textSize = 16f
            setTypeface(typeface, android.graphics.Typeface.BOLD)
            setTextColor(COLOR_TITULO)
            setPadding(0, dp(18), 0, dp(6))
        })
    }

    private fun filaColor(nombre: String, clave: String) {
        filaSwatch(nombre, tema.color(clave)) { hex ->
            tema.json.put(clave, hex)
            guardar()
        }
    }

    private fun filaSwatch(nombre: String, color: Int, alCambiar: (String) -> Unit) {
        val muestra = View(this).apply { background = fondoMuestra(color) }
        val fila = LinearLayout(this).apply {
            gravity = Gravity.CENTER_VERTICAL
            setPadding(0, dp(6), 0, dp(6))
            addView(TextView(context).apply { text = nombre; textSize = 14f; setTextColor(COLOR_TEXTO) }, LinearLayout.LayoutParams(0, -2, 1f))
            addView(muestra, LinearLayout.LayoutParams(dp(56), dp(32)))
            setOnClickListener {
                val inicial = ((muestra.tag as? Int) ?: color)
                dialogoColor(nombre, inicial) { nuevo ->
                    muestra.tag = nuevo
                    muestra.background = fondoMuestra(nuevo)
                    alCambiar(Tema.hex(nuevo))
                }
            }
        }
        contenido.addView(fila)
    }

    private fun fondoMuestra(color: Int) = GradientDrawable().apply {
        cornerRadius = dp(8).toFloat()
        setColor(color)
        setStroke(dp(1), Color.parseColor("#33000000"))
    }

    private fun deslizador(nombre: String, clave: String, minimo: Int, maximo: Int, unidad: String, defecto: Int = maximo) {
        val inicial = tema.numero(clave, defecto).coerceIn(minimo, maximo)
        val etiqueta = TextView(this).apply { text = "$nombre: $inicial$unidad"; setTextColor(COLOR_TEXTO); setPadding(0, dp(6), 0, 0) }
        contenido.addView(etiqueta)
        contenido.addView(SeekBar(this).apply {
            max = maximo - minimo
            progress = inicial - minimo
            setOnSeekBarChangeListener(object : SeekBar.OnSeekBarChangeListener {
                override fun onProgressChanged(s: SeekBar, p: Int, u: Boolean) {
                    etiqueta.text = "$nombre: ${p + minimo}$unidad"
                    if (u) {
                        tema.json.put(clave, p + minimo)
                        refrescarPrevia()
                    }
                }
                override fun onStartTrackingTouch(s: SeekBar) {}
                override fun onStopTrackingTouch(s: SeekBar) = guardar()
            })
        })
    }

    private fun casilla(nombre: String, clave: String, defecto: Boolean = true) {
        contenido.addView(CheckBox(this).apply {
            text = nombre
            setTextColor(COLOR_TEXTO)
            isChecked = tema.bool(clave, defecto)
            setOnCheckedChangeListener { _, marcado ->
                tema.json.put(clave, marcado)
                guardar()
            }
        })
    }

    private fun dialogoColor(titulo: String, inicial: Int, alAceptar: (Int) -> Unit) {
        var actual = inicial or (0xFF shl 24)
        val muestra = View(this).apply { background = fondoMuestra(actual) }
        val hex = EditText(this).apply { setText(Tema.hex(actual)); setSingleLine() }
        var interno = false

        val selector = SelectorColorView(this, actual) { c ->
            actual = c
            muestra.background = fondoMuestra(c)
            interno = true
            hex.setText(Tema.hex(c))
            interno = false
        }
        hex.addTextChangedListener(object : TextWatcher {
            override fun afterTextChanged(e: Editable) {
                if (interno) return
                val t = e.toString().trim()
                if (t.length == 7 && t.startsWith("#")) {
                    try {
                        actual = Color.parseColor(t)
                        muestra.background = fondoMuestra(actual)
                        selector.ponerColor(actual)
                    } catch (_: IllegalArgumentException) {
                    }
                }
            }
            override fun beforeTextChanged(s: CharSequence, a: Int, b: Int, c: Int) {}
            override fun onTextChanged(s: CharSequence, a: Int, b: Int, c: Int) {}
        })

        val caja = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL; setPadding(dp(20), dp(12), dp(20), 0) }
        caja.addView(selector, LinearLayout.LayoutParams(-1, -2))
        val fila = LinearLayout(this).apply { gravity = Gravity.CENTER_VERTICAL; setPadding(0, dp(12), 0, 0) }
        fila.addView(muestra, LinearLayout.LayoutParams(dp(56), dp(40)))
        fila.addView(hex, LinearLayout.LayoutParams(0, -2, 1f).apply { marginStart = dp(12) })
        caja.addView(fila)

        AlertDialog.Builder(this)
            .setTitle(titulo)
            .setView(caja)
            .setPositiveButton("Aceptar") { _, _ -> alAceptar(actual) }
            .setNegativeButton("Cancelar", null)
            .show()
    }

    private fun refrescarPrevia() {
        val anchoDp = ((resources.displayMetrics.widthPixels / resources.displayMetrics.density).toInt() - 24).coerceAtLeast(200)
        val rv = WidgetRender.construir(this, Horario.cargar(this), tema, LocalDate.now(), 0, anchoDp, altoPreviaDp)
        previa.removeAllViews()
        previa.addView(rv.apply(this, previa))
    }

    private fun guardar() {
        Tema.guardar(this, tema)
        refrescarPrevia()
        HorarioWidgetProvider.actualizarTodos(this)
    }

    private fun fijarWidget() {
        val mgr = getSystemService(AppWidgetManager::class.java)
        if (mgr.isRequestPinAppWidgetSupported) {
            mgr.requestPinAppWidget(ComponentName(this, HorarioWidgetProvider::class.java), null, null)
        } else {
            Toast.makeText(this, "Mantén presionada la pantalla de inicio y elige Widgets > Horario Widget", Toast.LENGTH_LONG).show()
        }
    }

    private fun elegirImagen() = abrirDocumento("image/*", PEDIR_IMAGEN)
    private fun elegirJson() = abrirDocumento("*/*", PEDIR_JSON)

    private fun abrirDocumento(tipo: String, codigo: Int) {
        startActivityForResult(Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType(tipo), codigo)
    }

    override fun onActivityResult(codigo: Int, resultado: Int, datos: Intent?) {
        super.onActivityResult(codigo, resultado, datos)
        val uri = datos?.data
        if (resultado != RESULT_OK || uri == null) return
        when (codigo) {
            PEDIR_IMAGEN -> guardarImagen(uri)
            PEDIR_JSON -> importarJson(uri)
        }
    }

    private fun guardarImagen(uri: Uri) {
        try {
            val opciones = BitmapFactory.Options().apply { inJustDecodeBounds = true }
            contentResolver.openInputStream(uri)!!.use { BitmapFactory.decodeStream(it, null, opciones) }
            var muestreo = 1
            while (maxOf(opciones.outWidth, opciones.outHeight) / muestreo > 1600) muestreo *= 2
            val bmp = contentResolver.openInputStream(uri)!!.use {
                BitmapFactory.decodeStream(it, null, BitmapFactory.Options().apply { inSampleSize = muestreo })
            } ?: throw IllegalArgumentException()
            val archivo = File(filesDir, "fondo.jpg")
            archivo.outputStream().use { bmp.compress(Bitmap.CompressFormat.JPEG, 88, it) }
            bmp.recycle()
            tema.json.put("imagen", archivo.absolutePath)
            tema.json.put("tipoFondo", "imagen")
            guardar()
            construirOpciones()
        } catch (_: Exception) {
            Toast.makeText(this, "No se pudo abrir esa imagen", Toast.LENGTH_LONG).show()
        }
    }

    private fun importarJson(uri: Uri) {
        try {
            val texto = contentResolver.openInputStream(uri)!!.bufferedReader().use { it.readText() }
            Horario(JSONObject(texto))
            Horario.archivoPropio(this).writeText(texto)
            guardar()
            construirOpciones()
            Toast.makeText(this, "Horario importado", Toast.LENGTH_SHORT).show()
        } catch (e: Exception) {
            Toast.makeText(this, "El JSON no es válido: ${e.message}", Toast.LENGTH_LONG).show()
        }
    }

    private fun dp(v: Int) = (v * resources.displayMetrics.density).toInt()

    private companion object {
        const val PEDIR_IMAGEN = 1
        const val PEDIR_JSON = 2
        val COLOR_PAGINA = Color.parseColor("#F4F6FA")
        val COLOR_TITULO = Color.parseColor("#1A3E7A")
        val COLOR_TEXTO = Color.parseColor("#2B3442")
    }
}
