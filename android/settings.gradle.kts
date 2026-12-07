pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}
dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
        // Explicit local-only opt-in for testing an unpublished Android Common candidate.
        providers.gradleProperty("androidCommonCandidateRepository").orNull?.let { candidate ->
            exclusiveContent {
                forRepository { maven { url = uri(candidate) } }
                filter {
                    includeModule("net.everyonesoftware.android", "apk-transfer")
                    includeModule("net.everyonesoftware.android", "updates-ui")
                    includeModule("net.everyonesoftware.android", "launcher-icons")
                }
            }
        }
        val mirror = providers.environmentVariable("ANDROID_COMMON_MAVEN_MIRROR").orNull?.takeIf { it.isNotBlank() } ?: "https://everyonesoftware.github.io/android-common-maven/maven2/"
        if (!providers.gradleProperty("androidCommonCandidateRepository").isPresent) {
            val endpoint = uri(mirror)
            require(endpoint.scheme == "https" && endpoint.host != null && endpoint.userInfo == null &&
                endpoint.query == null && endpoint.fragment == null) { "Android Common Maven mirror must be a public HTTPS URL" }
            exclusiveContent {
                forRepository { maven { url = endpoint } }
                filter {
                    includeModule("net.everyonesoftware.android", "apk-transfer")
                    includeModule("net.everyonesoftware.android", "launcher-icons")
                    includeModule("net.everyonesoftware.android", "updates-ui")
                }
            }
        }
        google()
        mavenCentral()
    }
}
rootProject.name = "Music"
include(":app")
