package com.francisca.horario

import android.app.AlarmManager
import android.app.PendingIntent
import android.appwidget.AppWidgetManager
import android.appwidget.AppWidgetProvider
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.os.Bundle
import android.widget.RemoteViews
import java.time.LocalDate
import java.time.ZoneId

class HorarioWidgetProvider : AppWidgetProvider() {

    override fun onUpdate(ctx: Context, mgr: AppWidgetManager, ids: IntArray) {
        pintar(ctx, mgr, ids)
        programarMedianoche(ctx)
    }

    override fun onAppWidgetOptionsChanged(ctx: Context, mgr: AppWidgetManager, id: Int, opciones: Bundle) {
        pintar(ctx, mgr, intArrayOf(id))
    }

    override fun onDeleted(ctx: Context, ids: IntArray) {
        val edit = prefs(ctx).edit()
        ids.forEach { edit.remove(claveDesplazamiento(it)) }
        edit.apply()
    }

    override fun onDisabled(ctx: Context) {
        ctx.getSystemService(AlarmManager::class.java).cancel(intentAlarma(ctx))
    }

    override fun onReceive(ctx: Context, intent: Intent) {
        val id = intent.getIntExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, AppWidgetManager.INVALID_APPWIDGET_ID)
        when (intent.action) {
            ACCION_ANTERIOR -> mover(ctx, id, -1)
            ACCION_SIGUIENTE -> mover(ctx, id, 1)
            ACCION_HOY -> {
                prefs(ctx).edit().remove(claveDesplazamiento(id)).apply()
                pintar(ctx, AppWidgetManager.getInstance(ctx), intArrayOf(id))
            }
            ACCION_MEDIANOCHE,
            Intent.ACTION_BOOT_COMPLETED,
            Intent.ACTION_MY_PACKAGE_REPLACED,
            Intent.ACTION_TIME_CHANGED,
            Intent.ACTION_TIMEZONE_CHANGED,
            Intent.ACTION_DATE_CHANGED -> actualizarTodos(ctx)
            else -> super.onReceive(ctx, intent)
        }
    }

    private fun mover(ctx: Context, id: Int, delta: Int) {
        val p = prefs(ctx)
        p.edit().putInt(claveDesplazamiento(id), p.getInt(claveDesplazamiento(id), 0) + delta).apply()
        pintar(ctx, AppWidgetManager.getInstance(ctx), intArrayOf(id))
    }

    companion object {
        private const val ACCION_ANTERIOR = "com.francisca.horario.ANTERIOR"
        private const val ACCION_SIGUIENTE = "com.francisca.horario.SIGUIENTE"
        private const val ACCION_HOY = "com.francisca.horario.HOY"
        private const val ACCION_MEDIANOCHE = "com.francisca.horario.MEDIANOCHE"
        private const val CLAVE_LUNES = "lunes_visible"

        // Diez minutos es la ventana más corta que Android permite sin el permiso de alarmas exactas.
        private const val VENTANA_ALARMA_MS = 10 * 60 * 1000L

        private fun prefs(ctx: Context) = ctx.getSharedPreferences("widget", Context.MODE_PRIVATE)
        private fun claveDesplazamiento(id: Int) = "desplazamiento_$id"

        fun actualizarTodos(ctx: Context) {
            val mgr = AppWidgetManager.getInstance(ctx)
            pintar(ctx, mgr, mgr.getAppWidgetIds(ComponentName(ctx, HorarioWidgetProvider::class.java)))
            programarMedianoche(ctx)
        }

        private fun pintar(ctx: Context, mgr: AppWidgetManager, ids: IntArray) {
            if (ids.isEmpty()) return
            val hoy = LocalDate.now()
            volverAEstaSemanaSiCambio(ctx, hoy)
            val horario = Horario.cargar(ctx)
            val tema = Tema.actual(ctx)
            val p = prefs(ctx)
            for (id in ids) {
                val o = mgr.getAppWidgetOptions(id)
                val ancho = o.getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_WIDTH, 0).takeIf { it > 0 } ?: 360
                val alto = o.getInt(AppWidgetManager.OPTION_APPWIDGET_MAX_HEIGHT, 0).takeIf { it > 0 } ?: 300
                val rv = WidgetRender.construir(
                    ctx, horario, tema, hoy, p.getInt(claveDesplazamiento(id), 0), ancho, alto,
                ) { conectarBotones(ctx, it, id) }
                mgr.updateAppWidget(id, rv)
            }
        }

        /** Al entrar una semana nueva, todos los widgets vuelven a mostrar la semana actual. */
        private fun volverAEstaSemanaSiCambio(ctx: Context, hoy: LocalDate) {
            val p = prefs(ctx)
            val lunes = Horario.lunesVisible(hoy).toString()
            if (p.getString(CLAVE_LUNES, null) == lunes) return
            val edit = p.edit()
            p.all.keys.filter { it.startsWith("desplazamiento_") }.forEach { edit.remove(it) }
            edit.putString(CLAVE_LUNES, lunes).apply()
        }

        private fun conectarBotones(ctx: Context, rv: RemoteViews, id: Int) {
            rv.setOnClickPendingIntent(R.id.btn_anterior, intentAccion(ctx, ACCION_ANTERIOR, id, 1))
            rv.setOnClickPendingIntent(R.id.btn_hoy, intentAccion(ctx, ACCION_HOY, id, 2))
            rv.setOnClickPendingIntent(R.id.btn_siguiente, intentAccion(ctx, ACCION_SIGUIENTE, id, 3))
            val abrir = Intent(ctx, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            rv.setOnClickPendingIntent(
                R.id.zona_titulo,
                PendingIntent.getActivity(ctx, id * 10 + 4, abrir, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE),
            )
        }

        private fun intentAccion(ctx: Context, accion: String, id: Int, n: Int): PendingIntent {
            val i = Intent(ctx, HorarioWidgetProvider::class.java)
                .setAction(accion)
                .putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, id)
            return PendingIntent.getBroadcast(ctx, id * 10 + n, i, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE)
        }

        private fun intentAlarma(ctx: Context): PendingIntent {
            val i = Intent(ctx, HorarioWidgetProvider::class.java).setAction(ACCION_MEDIANOCHE)
            return PendingIntent.getBroadcast(ctx, 0, i, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE)
        }

        private fun programarMedianoche(ctx: Context) {
            val zona = ZoneId.systemDefault()
            val proxima = LocalDate.now().plusDays(1).atStartOfDay(zona).toInstant().toEpochMilli() + 5000
            ctx.getSystemService(AlarmManager::class.java)
                .setWindow(AlarmManager.RTC, proxima, VENTANA_ALARMA_MS, intentAlarma(ctx))
        }
    }
}
