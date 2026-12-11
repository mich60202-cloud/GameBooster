buildscript {
    repositories {
        google()
        mavenCentral()
    }
    dependencies {
        classpath("org.jetbrains.kotlin:kotlin-gradle-plugin:2.0.21")
        // Android plugins only when an SDK is present (see settings.gradle.kts).
        val hasSdk = file("local.properties").exists() ||
            System.getenv("ANDROID_HOME") != null || System.getenv("ANDROID_SDK_ROOT") != null
        if (hasSdk) {
            classpath("com.android.tools.build:gradle:8.7.3")
            classpath("org.jetbrains.kotlin:compose-compiler-gradle-plugin:2.0.21")
        }
    }
}
