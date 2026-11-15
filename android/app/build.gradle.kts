plugins {
    id("com.android.application")
}

android {
    namespace = "com.francisca.horario"
    compileSdk = 37

    defaultConfig {
        applicationId = "com.francisca.horario"
        minSdk = 30
        targetSdk = 36
        versionCode = 6
        versionName = "1.5"
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    // El horario y los temas viven en una sola carpeta compartida con la app de Windows.
    sourceSets {
        getByName("main") {
            assets.directories.add("../../horario")
        }
    }
}
