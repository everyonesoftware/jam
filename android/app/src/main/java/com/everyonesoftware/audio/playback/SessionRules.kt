package com.everyonesoftware.audio.playback

import com.everyonesoftware.audio.data.ListeningSession
import com.everyonesoftware.audio.data.Song
import kotlin.random.Random

/** Bits deliberately retain the old stored Media3 values for song-only and queue-only. */
enum class RepeatScope(val bit: Int) {
    SONG(1), QUEUE(2);

    fun isEnabled(setting: Int): Boolean = setting and bit != 0
}

/** Queue transitions are kept independent from Android so lifecycle rules are testable. */
object SessionRules {
    private const val REPEAT_BOTH = 3
    fun start(connectionId: String, playlistId: String, playlistName: String, songs: List<Song>, random: Random = Random.Default, sourceType: String = "playlist", shuffle: Boolean = true): ListeningSession {
        require(songs.isNotEmpty()) { "This collection has no playable songs." }
        require(connectionId.isNotBlank() && playlistId.isNotBlank()) { "A collection and connection are required." }
        require(sourceType in setOf("playlist", "album", "song", "artist")) { "Unsupported playback source." }
        return ListeningSession(connectionId, playlistId, playlistName, if (shuffle) songs.shuffled(random) else songs, shuffle = shuffle,
            queueId = java.util.UUID.randomUUID().toString(), sourceType = sourceType)
    }
    fun restore(session: ListeningSession): ListeningSession {
        require(session.queue.isNotEmpty()) { "The saved queue is empty." }
        return session.copy(
            index = session.index.coerceIn(session.queue.indices),
            positionMs = session.positionMs.coerceAtLeast(0),
            repeatMode = if (session.repeatMode == REPEAT_BOTH) REPEAT_BOTH else session.repeatMode.coerceIn(0, 2),
            played = session.played.filter { it in session.occurrences }.takeLast(PlaybackHistory.MAX_VISITS),
        )
    }
    fun progress(session: ListeningSession, index: Int, positionMs: Long, repeatMode: Int): ListeningSession =
        restore(session.copy(index = index, positionMs = positionMs, repeatMode = repeatMode))

    /** One-shot action: the legacy persisted shuffle flag is not a mode. */
    fun shuffleUpNext(session: ListeningSession, random: Random = Random.Default): ListeningSession {
        if (session.index !in session.queue.indices || session.queue.size - session.index - 1 < 2) return session
        val suffix = ((session.index + 1)..session.queue.lastIndex).toList()
        val pending = suffix.shuffled(random).let { if (it == suffix) it.drop(1) + it.first() else it }
        val order = (0..session.index).toList() + pending
        return session.copy(queue = order.map { session.queue[it] }, occurrenceIds = order.map { session.occurrences[it] })
    }
}
