import groovy.json.JsonSlurper

plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("org.jetbrains.kotlin.plugin.compose")
    id("org.jetbrains.kotlin.plugin.serialization")
    id("com.google.devtools.ksp")
}

// CI supplies the full-history count; local builds derive the same value from Git.
fun gitText(vararg arguments: String): String? {
    val output = providers.exec {
        commandLine("git", *arguments)
        workingDir(rootProject.rootDir)
        isIgnoreExitValue = true
    }
    return if (output.result.get().exitValue == 0) output.standardOutput.asText.get().trim() else null
}
val countText = providers.gradleProperty("audioCommitCount").orNull ?: run {
    require(gitText("rev-parse", "--is-shallow-repository") != "true") { "Versioning requires full Git history; fetch with depth 0." }
    gitText("rev-list", "--count", "HEAD") ?: "0" // Unborn/exported developer tree only.
}
require(Regex("0|[1-9][0-9]*").matches(countText)) { "audioCommitCount must be a non-negative decimal integer." }
val commitCount = requireNotNull(countText.toLongOrNull()?.takeIf { it <= 2_100_000_000L }) { "Commit count exceeds Android's versionCode range." }
val releaseKeyPath = providers.environmentVariable("AUDIO_KEYSTORE_PATH").orNull
val releaseStorePassword = providers.environmentVariable("AUDIO_KEYSTORE_PASSWORD").orNull
val releaseKeyAlias = providers.environmentVariable("AUDIO_KEY_ALIAS").orNull
val releaseKeyPassword = providers.environmentVariable("AUDIO_KEY_PASSWORD").orNull
val signingValues = listOf(releaseKeyPath, releaseStorePassword, releaseKeyAlias, releaseKeyPassword)
val releaseSigningConfigured = signingValues.all { !it.isNullOrEmpty() }
require(signingValues.all { it.isNullOrEmpty() } || releaseSigningConfigured) { "Set all four AUDIO release-signing environment variables, or none for debug builds." }

android {
    namespace = "com.everyonesoftware.audio"
    compileSdk = 36
    buildToolsVersion = "36.0.0"
    defaultConfig {
        applicationId = "com.everyonesoftware.audio"
        minSdk = 26
        targetSdk = 36
        versionCode = commitCount.coerceAtLeast(1).toInt()
        versionName = "0.1.$commitCount"
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
    }
    buildFeatures { compose = true; buildConfig = true }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions { jvmTarget = "17" }
    packaging { resources.excludes += "/META-INF/{AL2.0,LGPL2.1}" }
    testOptions { unitTests.isReturnDefaultValues = true }
    signingConfigs {
        if (releaseSigningConfigured) {
            create("release") {
                storeFile = file(requireNotNull(releaseKeyPath))
                storePassword = releaseStorePassword
                keyAlias = releaseKeyAlias
                keyPassword = releaseKeyPassword
            }
        }
    }
    buildTypes {
        release {
            if (releaseSigningConfigured) signingConfig = signingConfigs.getByName("release")
            isMinifyEnabled = false
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
        }
    }
}

val validateReleaseSigning by tasks.registering {
    doLast {
        check(commitCount > 0) { "Release builds need a positive committed Git count (audioCommitCount)." }
        check(releaseSigningConfigured) { "Release signing is required. Set AUDIO_KEYSTORE_PATH, AUDIO_KEYSTORE_PASSWORD, AUDIO_KEY_ALIAS and AUDIO_KEY_PASSWORD." }
        check(file(requireNotNull(releaseKeyPath)).isFile) { "The release keystore file is missing." }
    }
}
tasks.matching { it.name == "preReleaseBuild" }.configureEach { dependsOn(validateReleaseSigning) }

@CacheableTask
abstract class PackageJamPalettes : DefaultTask() {
    @get:InputFile
    @get:PathSensitive(PathSensitivity.NAME_ONLY)
    abstract val source: RegularFileProperty

    @get:OutputDirectory
    abstract val output: DirectoryProperty

    @TaskAction
    fun copyPalette() {
        source.get().asFile.copyTo(output.file("jam-palettes.json").get().asFile, overwrite = true)
    }
}

@CacheableTask
abstract class GenerateJamLauncherIcons : DefaultTask() {
    @get:InputFile
    @get:PathSensitive(PathSensitivity.NONE)
    abstract val palettes: RegularFileProperty

    @get:InputFile
    @get:PathSensitive(PathSensitivity.NONE)
    abstract val foreground: RegularFileProperty

    @get:OutputDirectory
    abstract val output: DirectoryProperty

    @TaskAction
    fun generate() {
        val root = output.get().asFile
        root.deleteRecursively()
        fun resource(directory: String, name: String, xml: String) {
            root.resolve("$directory/$name.xml").apply { parentFile.mkdirs(); writeText(xml) }
        }
        val template = foreground.get().asFile.readText()
        val colors = StringBuilder("<resources>\n")
        for (entry in JsonSlurper().parse(palettes.get().asFile) as List<*>) {
            val palette = entry as Map<*, *>
            fun color(key: String) = (palette[key] as String).also { require(it.matches(Regex("#[0-9a-fA-F]{6}"))) }
            val flavor = palette["flavor"] as String
            val mode = palette["mode"] as String
            require(flavor.matches(Regex("[a-z]+")) && mode in listOf("dark", "light"))
            if (flavor == "strawberry" && mode == "dark") continue // Keep the original default art.
            val name = "ic_launcher_${flavor}_$mode"
            val dark = mode == "dark"
            val body = color("accent")
            val lidAndLabel = if (dark) color("text") else color("onAccent")
            val note = if (dark) color("onAccent") else color("accent")
            val background = color("background")
            colors.append("    <color name=\"${name}_background\">$background</color>\n")
            resource("drawable", "${name}_foreground", template
                .replace("#FFF0C9", lidAndLabel)
                .replace("#F99197", body)
                .replace("#762747", note)
                .replace("#F9AB78", body))
            for (api in listOf(26, 33)) {
                val monochrome = if (api == 33) "\n    <monochrome android:drawable=\"@drawable/ic_audio_monochrome\" />" else ""
                resource("mipmap-anydpi-v$api", name, """
                    <adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
                        <background android:drawable="@color/${name}_background" />
                        <foreground android:drawable="@drawable/${name}_foreground" />$monochrome
                    </adaptive-icon>
                """.trimIndent() + "\n")
            }
        }
        resource("values", "jam_launcher_colors", colors.append("</resources>\n").toString())
    }
}

androidComponents.onVariants { variant ->
    val variantName = variant.name.replaceFirstChar { it.uppercaseChar() }
    val paletteSource = rootProject.layout.projectDirectory.file("../shared/themes/jam-palettes.json")
    val palette = tasks.register<PackageJamPalettes>("package${variantName}JamPalettes") {
        source.set(paletteSource)
        output.set(layout.buildDirectory.dir("generated/jam-palettes/${variant.name}"))
    }
    variant.sources.assets!!.addGeneratedSourceDirectory(palette, PackageJamPalettes::output)
    val icons = tasks.register<GenerateJamLauncherIcons>("generate${variantName}JamLauncherIcons") {
        palettes.set(paletteSource)
        foreground.set(layout.projectDirectory.file("src/main/res/drawable/ic_audio_foreground.xml"))
        output.set(layout.buildDirectory.dir("generated/jam-launcher-icons/${variant.name}"))
    }
    variant.sources.res!!.addGeneratedSourceDirectory(icons, GenerateJamLauncherIcons::output)
}

dependencies {
    implementation("net.everyonesoftware.android:updates-ui:0.1.10")
    implementation("net.everyonesoftware.android:launcher-icons:0.1.10")
    val composeBom = platform("androidx.compose:compose-bom:2025.11.01")
    implementation(composeBom)
    androidTestImplementation(composeBom)
    implementation("androidx.core:core-ktx:1.17.0")
    implementation("androidx.activity:activity-compose:1.11.0")
    implementation("androidx.lifecycle:lifecycle-viewmodel-compose:2.9.4")
    implementation("androidx.lifecycle:lifecycle-runtime-compose:2.9.4")
    implementation("androidx.compose.ui:ui")
    implementation("androidx.compose.ui:ui-tooling-preview")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.material:material-icons-extended")
    debugImplementation("androidx.compose.ui:ui-tooling")
    debugImplementation("androidx.compose.ui:ui-test-manifest")
    implementation("androidx.media3:media3-exoplayer:1.8.0")
    implementation("androidx.media3:media3-session:1.8.0")
    implementation("androidx.media3:media3-datasource-okhttp:1.8.0")
    implementation("androidx.room:room-runtime:2.8.3")
    implementation("androidx.room:room-ktx:2.8.3")
    ksp("androidx.room:room-compiler:2.8.3")
    implementation("androidx.datastore:datastore-preferences:1.1.7")
    implementation("org.jetbrains.kotlinx:kotlinx-coroutines-android:1.10.2")
    implementation("org.jetbrains.kotlinx:kotlinx-serialization-json:1.9.0")
    implementation("com.squareup.okhttp3:okhttp:4.12.0")
    implementation("io.coil-kt:coil-compose:2.7.0")
    testImplementation("junit:junit:4.13.2")
    testImplementation("org.jetbrains.kotlinx:kotlinx-coroutines-test:1.10.2")
    testImplementation("com.squareup.okhttp3:mockwebserver:4.12.0")
    androidTestImplementation("androidx.test.ext:junit:1.3.0")
    androidTestImplementation("androidx.test:runner:1.7.0")
    androidTestImplementation("androidx.test:rules:1.7.0")
    androidTestImplementation("com.squareup.okhttp3:mockwebserver:4.12.0")
    androidTestImplementation("androidx.compose.ui:ui-test-junit4")
}
