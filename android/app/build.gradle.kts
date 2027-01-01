plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

val envVersionCode = System.getenv("QB_VERSION_CODE")?.toIntOrNull() ?: 10
val envVersionName = System.getenv("QB_VERSION_NAME")?.removePrefix("v")?.takeIf { it.isNotBlank() } ?: "1.1.0"
val keystorePath = System.getenv("ANDROID_KEYSTORE_PATH")
val hasReleaseKeystore = !keystorePath.isNullOrBlank() && file(keystorePath).exists()

android {
    namespace = "com.quickbeam.app"
    compileSdk = 34

    defaultConfig {
        applicationId = "com.quickbeam.app"
        minSdk = 26
        targetSdk = 34
        versionCode = envVersionCode
        versionName = envVersionName
    }

    signingConfigs {
        if (hasReleaseKeystore) {
            create("release") {
                storeFile = file(keystorePath!!.trim())
                storeType = "PKCS12"
                storePassword = System.getenv("ANDROID_KEYSTORE_PASSWORD")?.trim()
                keyAlias = System.getenv("ANDROID_KEY_ALIAS")?.trim()
                keyPassword = System.getenv("ANDROID_KEY_PASSWORD")?.trim()
            }
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = false
            signingConfig = if (hasReleaseKeystore) signingConfigs.getByName("release") else signingConfigs.getByName("debug")
            proguardFiles(
                getDefaultProguardFile("proguard-android-optimize.txt"),
                "proguard-rules.pro"
            )
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    kotlinOptions {
        jvmTarget = "17"
    }
}

dependencies {
    implementation("androidx.core:core-ktx:1.13.1")
    implementation("androidx.appcompat:appcompat:1.7.0")
    implementation("com.squareup.okhttp3:okhttp:4.12.0")
}
