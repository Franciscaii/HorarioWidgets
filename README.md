<p align="center">
  <img src="recursos/icono.png" width="120" alt="Icono de Horario Widget">
</p>

<h1 align="center">Horario Widget</h1>

<p align="center">
  Tu horario semanal como widget en el celular Android y en el escritorio de Windows 11.<br>
  Cambia de semana solo según la fecha y se personaliza por completo.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/versión-1.5-6D3BEF" alt="Versión 1.5">
  <img src="https://img.shields.io/badge/Android-11%2B-3DDC84" alt="Android 11 o superior">
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4" alt="Windows 10 y 11">
</p>

---

## Video

Mira la app funcionando en el celular y en el PC:

<p align="center">
  <a href="https://youtu.be/teEUCiJnlcg">
    <img src="https://img.youtube.com/vi/teEUCiJnlcg/hqdefault.jpg" width="480" alt="Video de Horario Widget en YouTube">
  </a>
</p>

<p align="center"><a href="https://youtu.be/teEUCiJnlcg">Ver en YouTube</a></p>

---

## Descargas

Los ejecutables listos para instalar están en la carpeta [`dist/`](dist/) del repositorio:

| Plataforma | Archivo | Ubicación |
|---|---|---|
| Android | [`HorarioWidget.apk`](dist/HorarioWidget.apk) | `dist/HorarioWidget.apk` |
| Windows | [`HorarioWidget.exe`](dist/HorarioWidget.exe) | `dist/HorarioWidget.exe` |

Al abrir el archivo en GitHub, usa el botón de descarga (*Download raw file*).

---

## Contenido

1. [Video](#video)
2. [Descargas](#descargas)
3. [Qué hace](#qué-hace)
4. [Instalación](#instalación)
5. [Uso](#uso)
6. [Personalización](#personalización)
7. [Editar el horario](#editar-el-horario)
8. [Compilar](#compilar)
9. [Estructura del proyecto](#estructura-del-proyecto)
10. [Problemas comunes](#problemas-comunes)

---

## Qué hace

| Función | Detalle |
|---|---|
| Widget en Android | Se fija en la pantalla de inicio y se puede redimensionar |
| Widget en Windows | Queda fijo en el escritorio, incluso con *Mostrar escritorio* (Win + D) |
| Cambio de semana automático | Al empezar una semana nueva, el widget la muestra solo |
| Navegación | Botones `<` `Hoy` `>` para ver otras semanas |
| Un solo horario | Las dos apps leen el mismo archivo `horario.json` |
| Semanas especiales | Feriados, clases suspendidas o bloques que cambian según la fecha |

```mermaid
flowchart LR
    J["horario.json<br>horario base + excepciones"] --> A["App Android"]
    J --> W["App Windows"]
    F["Fecha de hoy"] --> A
    F --> W
    A --> WA["Widget en el celular"]
    W --> WW["Widget en el escritorio"]
```

> El domingo ya se muestra la semana siguiente, porque la grilla va de lunes a sábado.

---

## Instalación

### Android

1. Descarga [`dist/HorarioWidget.apk`](dist/HorarioWidget.apk), cópialo al celular y ábrelo.
2. Si lo pide, permite *Instalar apps desconocidas*.
3. Abre **Horario Widget** y toca **Añadir widget a la pantalla de inicio**.

> Para actualizar, instala el APK nuevo encima del anterior. El tema y el horario se conservan.

### Windows

1. Descarga y ejecuta [`dist/HorarioWidget.exe`](dist/HorarioWidget.exe). No necesita instalación.
2. El widget aparece en la esquina superior derecha del escritorio.
3. Arranca solo con Windows. Para desactivarlo: clic derecho > **Iniciar con Windows**.

---

## Uso

| Acción | Android | Windows |
|---|---|---|
| Ver otra semana | `<` y `>` | `<` y `>` |
| Volver a esta semana | `Hoy` | `Hoy` |
| Abrir la personalización | Tocar el título del widget | Clic derecho > **Personalizar tema** |
| Mover | Mantener presionado el widget | Arrastrar la cabecera |
| Cambiar el tamaño | Mantener presionado y ajustar los bordes | Arrastrar la esquina inferior derecha |

### Menú del widget en Windows

Se abre con clic derecho sobre el widget o en su icono de la bandeja.

| Opción | Para qué sirve |
|---|---|
| Personalizar tema | Colores, fondo, transparencia y textos |
| Volver a esta semana | Igual que `Hoy` |
| Editar horario (JSON) | Abre el horario en el Bloc de notas |
| Restaurar horario original | Vuelve al horario que trae la app |
| Fijo en el escritorio | Queda detrás de las ventanas (opción por defecto) |
| Siempre encima | Queda por sobre todas las ventanas |
| Bloquear posición y tamaño | Evita moverlo sin querer |
| Iniciar con Windows | Lo abre al encender el PC |
| Mostrar widget | Lo oculta o lo muestra |

---

## Personalización

### Temas

| Tema | Estilo |
|---|---|
| Clásico | Cabecera azul y fondo blanco |
| Noche | Oscuro con bloques en tonos profundos |
| Castillo | Café y dorado con degradado |
| Cristal | Transparente, para usar sobre el fondo de pantalla |
| Menta | Verde agua y blanco |
| Lavanda | Morado suave |
| Atardecer | Rosado y durazno con degradado |

Al elegir un tema se mantienen tus ajustes de negrita, tamaño de las horas y franja de horas.

### Ajustes

| Sección | Opciones |
|---|---|
| Colores | Cabecera, fila de días, día de hoy, textos y cada asignatura |
| Fondo | Sólido, degradado o una imagen tuya |
| Transparencia | Fondo, cabecera, bloques de clases y franja de horas |
| Forma | Esquinas redondeadas |
| Texto | Tamaño de clases y días, y tamaño de las horas por separado |
| Mostrar | Horas en negrita, sala de cada bloque y resaltado del día de hoy |

Los colores se eligen con una barra de tono y un cuadro de brillo, o escribiendo el código, por ejemplo `#1A3E7A`.

---

## Editar el horario

El horario está en `horario/horario.json`, con dos partes:

- **`semana`:** lo que se repite todas las semanas.
- **`excepciones`:** los cambios en fechas puntuales.

### Claves

| Clave | Qué contiene |
|---|---|
| `titulo` | Texto de la cabecera del widget |
| `vigencia` | Fechas `desde` y `hasta` con clases. Fuera de ese rango el widget sale vacío |
| `franjas` | Los bloques horarios. El primero es el bloque 1 |
| `asignaturas` | Código de cada asignatura con su nombre, sala y color |
| `semana` | Para cada día (`LUN` a `SAB`), qué asignatura va en qué bloques |
| `excepciones` | Cambios entre `desde` y `hasta` |

### Tipos de excepción

| Clave | Efecto | Ejemplo |
|---|---|---|
| `quitar` | Saca una asignatura, o solo algunos de sus bloques | `"quitar": [{ "asignatura": "PT", "bloques": [3] }]` |
| `quitarTodo` | Deja esos días sin clases | `"quitarTodo": true` |
| `agregar` | Suma una clase que no está en la semana base | `"agregar": [{ "asignatura": "BD", "bloques": [1, 2] }]` |

### Ejemplo

```json
{
  "semana": {
    "JUE": [
      { "asignatura": "IE", "bloques": [1, 2, 3] },
      { "asignatura": "TD", "bloques": [5, 6] }
    ]
  },
  "excepciones": [
    { "desde": "2026-11-12", "hasta": "2026-11-12", "quitar": [{ "asignatura": "TD" }] },
    { "desde": "2026-12-22", "hasta": "2027-01-02", "quitarTodo": true }
  ]
}
```

### Dónde cambiarlo

| Plataforma | Cómo |
|---|---|
| Windows | Clic derecho > **Editar horario (JSON)**. Al guardar, el widget se actualiza solo |
| Android | En la app, **Importar horario.json** |
| Las dos | Edita `horario/horario.json` y vuelve a compilar |

---

## Compilar

### Requisitos

| App | Necesita |
|---|---|
| Android | Android Studio (incluye el SDK y el JDK) |
| Windows | Nada extra: usa el compilador de .NET Framework que trae Windows |

### Comandos

```bash
powershell -ExecutionPolicy Bypass -File compilar.ps1
```

| Opción | Resultado |
|---|---|
| Sin opciones | Compila las dos apps |
| `-SoloWindows` | Solo `HorarioWidget.exe` |
| `-SoloAndroid` | Solo `HorarioWidget.apk` |

Los ejecutables quedan en `dist/`.

---

## Estructura del proyecto

```
HorarioWidgets/
├── horario/        horario.json y temas.json, compartidos por las dos apps
├── android/        Proyecto Android (Kotlin, Gradle)
├── windows/        Widget de escritorio (C#, WPF)
├── recursos/       Icono de la app
├── dist/           APK y exe listos para instalar
└── compilar.ps1    Compila las dos apps
```

| Parte | Tecnología |
|---|---|
| Android | Kotlin, widget nativo con `RemoteViews` |
| Windows | C# 5 y WPF sobre .NET Framework 4.8 |
| Datos | JSON |

---

## Problemas comunes

| Problema | Solución |
|---|---|
| El celular no deja instalar el APK | Permite *Instalar apps desconocidas* para la app con la que lo abres |
| El widget de Android no cambió de semana | Puede tardar hasta 10 minutos después de la medianoche. Toca `Hoy` para actualizarlo al momento |
| El widget de Windows desapareció | Búscalo en la bandeja del sistema y elige **Mostrar widget** |
| No puedo mover el widget de Windows | Desmarca **Bloquear posición y tamaño** |
| El horario sale vacío | La fecha está fuera de `vigencia`. Amplía el `hasta` en `horario.json` |
| Cambié el JSON y aparece un aviso de error | Hay un error de formato, como una coma o una llave de más. El widget sigue mostrando el horario anterior |
