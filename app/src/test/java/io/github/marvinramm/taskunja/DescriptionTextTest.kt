package io.github.marvinramm.taskunja

import io.github.marvinramm.taskunja.util.DescriptionText
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class DescriptionTextTest {
    @Test fun dashBecomesBullet() {
        assertEquals("• " to 2, DescriptionText.formatInput("-", "- ", 2))
        assertEquals("Shopping\n• " to 11, DescriptionText.formatInput("Shopping\n-", "Shopping\n- ", 11))
        // A dash inside a line stays
        assertEquals("a - b" to 4, DescriptionText.formatInput("a -", "a - b", 4))
    }

    @Test fun enterContinuesList() {
        assertEquals("• Milk\n• " to 9, DescriptionText.formatInput("• Milk", "• Milk\n", 7))
        // Enter in the middle of a bullet line
        assertEquals("• Mi\n• lk" to 7, DescriptionText.formatInput("• Milk", "• Mi\nlk", 5))
        // Enter on a normal line does nothing special
        assertEquals("Milk\n" to 5, DescriptionText.formatInput("Milk", "Milk\n", 5))
    }

    @Test fun enterOnEmptyBulletEndsList() {
        assertEquals("• Milk\n" to 7, DescriptionText.formatInput("• Milk\n• ", "• Milk\n• \n", 10))
    }

    @Test fun htmlWithList() {
        assertEquals(
            "<p>Buy</p><ul><li><p>Milk</p></li><li><p>Eggs &amp; ham</p></li></ul><p>Done</p>",
            DescriptionText.toHtml("Buy\n• Milk\n• Eggs & ham\nDone"),
        )
        assertEquals("<p>a<br>b</p><p>c</p>", DescriptionText.toHtml("a\nb\n\nc"))
    }

    @Test fun hasText() {
        assertTrue(DescriptionText.hasText("<p>Hi</p>"))
        assertFalse(DescriptionText.hasText("<p></p>"))
        assertFalse(DescriptionText.hasText("<p>&nbsp;</p>"))
        assertFalse(DescriptionText.hasText(""))
    }
}
