package com.francisca.horario

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.LinearGradient
import android.graphics.Paint
import android.graphics.RectF
import android.graphics.Shader
import android.view.MotionEvent
import android.view.View

/** Selector de color: barra vertical de tono y cuadro de saturación y brillo. */
@SuppressLint("ViewConstructor")
class SelectorColorView(ctx: Context, inicial: Int, private val alCambiar: (Int) -> Unit) : View(ctx) {

    private val densidad = resources.displayMetrics.density
    private val radioMarca = 11 * densidad
    private val anchoBarra = 12 * densidad
    private val separacion = 14 * densidad

    private val hsv = FloatArray(3)
    private val barra = RectF()
    private val cuadro = RectF()
    private var arrastrandoBarra = false

    private val pincel = Paint(Paint.ANTI_ALIAS_FLAG)
    private val pincelBlanco = Paint(Paint.ANTI_ALIAS_FLAG).apply { shader = null }
    private val pincelNegro = Paint(Paint.ANTI_ALIAS_FLAG)
    private val pincelBarra = Paint(Paint.ANTI_ALIAS_FLAG)
    private val borde = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.STROKE; strokeWidth = 3 * densidad }

    init {
        Color.colorToHSV(inicial, hsv)
    }

    val color: Int get() = Color.HSVToColor(hsv)

    /** Actualiza las marcas desde un color escrito a mano, sin perder el tono en grises. */
    fun ponerColor(c: Int) {
        val nuevo = FloatArray(3)
        Color.colorToHSV(c, nuevo)
        if (nuevo[1] > 0f && nuevo[2] > 0f) hsv[0] = nuevo[0]
        hsv[1] = nuevo[1]
        hsv[2] = nuevo[2]
        invalidate()
    }

    override fun onMeasure(anchoSpec: Int, altoSpec: Int) {
        val ancho = MeasureSpec.getSize(anchoSpec)
        setMeasuredDimension(ancho, (ancho * 0.72f).toInt().coerceAtMost((280 * densidad).toInt()))
    }

    override fun onSizeChanged(w: Int, h: Int, oldw: Int, oldh: Int) {
        val arriba = radioMarca
        val abajo = h - radioMarca
        barra.set(radioMarca, arriba, radioMarca + anchoBarra, abajo)
        cuadro.set(barra.right + radioMarca + separacion, arriba, w - radioMarca, abajo)
        pincelBarra.shader = LinearGradient(
            0f, barra.top, 0f, barra.bottom,
            intArrayOf(Color.RED, Color.MAGENTA, Color.BLUE, Color.CYAN, Color.GREEN, Color.YELLOW, Color.RED),
            null, Shader.TileMode.CLAMP,
        )
        pincelBlanco.shader = LinearGradient(cuadro.left, 0f, cuadro.right, 0f, 0x00FFFFFF, Color.WHITE, Shader.TileMode.CLAMP)
        pincelNegro.shader = LinearGradient(0f, cuadro.top, 0f, cuadro.bottom, 0x00000000, Color.BLACK, Shader.TileMode.CLAMP)
    }

    override fun onDraw(canvas: Canvas) {
        canvas.drawRoundRect(barra, anchoBarra / 2, anchoBarra / 2, pincelBarra)

        pincel.color = Color.HSVToColor(floatArrayOf(hsv[0], 1f, 1f))
        canvas.drawRect(cuadro, pincel)
        canvas.drawRect(cuadro, pincelBlanco)
        canvas.drawRect(cuadro, pincelNegro)

        val yTono = barra.bottom - hsv[0] / 360f * barra.height()
        pincel.color = Color.HSVToColor(floatArrayOf(hsv[0], 1f, 1f))
        canvas.drawCircle(barra.centerX(), yTono, radioMarca - 2 * densidad, pincel)
        borde.color = Color.parseColor("#333333")
        canvas.drawCircle(barra.centerX(), yTono, radioMarca - 2 * densidad, borde)

        val x = cuadro.left + (1f - hsv[1]) * cuadro.width()
        val y = cuadro.top + (1f - hsv[2]) * cuadro.height()
        borde.color = Color.parseColor("#999999")
        canvas.drawCircle(x, y, radioMarca - 2 * densidad, borde)
    }

    @SuppressLint("ClickableViewAccessibility")
    override fun onTouchEvent(e: MotionEvent): Boolean {
        when (e.actionMasked) {
            MotionEvent.ACTION_DOWN -> {
                parent?.requestDisallowInterceptTouchEvent(true)
                arrastrandoBarra = e.x < cuadro.left - separacion / 2
                actualizar(e.x, e.y)
            }
            MotionEvent.ACTION_MOVE -> actualizar(e.x, e.y)
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> parent?.requestDisallowInterceptTouchEvent(false)
        }
        return true
    }

    private fun actualizar(x: Float, y: Float) {
        if (arrastrandoBarra) {
            hsv[0] = ((barra.bottom - y) / barra.height()).coerceIn(0f, 1f) * 359.9f
        } else {
            hsv[1] = 1f - ((x - cuadro.left) / cuadro.width()).coerceIn(0f, 1f)
            hsv[2] = 1f - ((y - cuadro.top) / cuadro.height()).coerceIn(0f, 1f)
        }
        invalidate()
        alCambiar(color)
    }
}
