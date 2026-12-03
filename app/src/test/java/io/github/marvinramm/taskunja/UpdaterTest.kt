package io.github.marvinramm.taskunja

import io.github.marvinramm.taskunja.update.Updater
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class UpdaterTest {
    @Test fun newerVersions() {
        assertTrue(Updater.isNewer("0.6.0", "0.5.0"))
        assertTrue(Updater.isNewer("v0.5.1", "0.5.0"))
        assertTrue(Updater.isNewer("0.10.0", "0.9.9"))
        assertTrue(Updater.isNewer("1.0", "0.9.9"))
    }

    @Test fun sameOrOlderVersions() {
        assertFalse(Updater.isNewer("0.5.0", "0.5.0"))
        assertFalse(Updater.isNewer("0.4.9", "0.5.0"))
        assertFalse(Updater.isNewer("0.5.0", "0.5.0-debug"))
    }
}
