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
                filter { includeModule("net.everyonesoftware.android", "updates-ui") }
            }
        }
        google()
        mavenCentral()
    }
}
rootProject.name = "Music"
include(":app")
