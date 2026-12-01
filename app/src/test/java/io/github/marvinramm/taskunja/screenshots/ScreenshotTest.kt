package io.github.marvinramm.taskunja.screenshots

import android.Manifest
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Canvas
import android.view.View
import android.widget.FrameLayout
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.shadow
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.junit4.createComposeRule
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performTextClearance
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.datastore.preferences.core.mutablePreferencesOf
import androidx.glance.ExperimentalGlanceApi
import androidx.glance.appwidget.GlanceAppWidget
import androidx.glance.appwidget.compose
import androidx.test.core.app.ApplicationProvider
import androidx.test.ext.junit.runners.AndroidJUnit4
import com.github.takahirom.roborazzi.captureRoboImage
import com.github.takahirom.roborazzi.captureScreenRoboImage
import io.github.marvinramm.taskunja.TaskunjaApp
import io.github.marvinramm.taskunja.data.prefs.ThemeMode
import io.github.marvinramm.taskunja.ui.MainViewModel
import io.github.marvinramm.taskunja.ui.TaskunjaNavHost
import io.github.marvinramm.taskunja.ui.components.AppLogo
import io.github.marvinramm.taskunja.ui.theme.TaskunjaTheme
import io.github.marvinramm.taskunja.widget.CountWidget
import io.github.marvinramm.taskunja.widget.QuickAddWidget
import io.github.marvinramm.taskunja.widget.TaskListWidget
import io.github.marvinramm.taskunja.widget.WidgetKeys
import kotlinx.coroutines.runBlocking
import org.junit.Assume.assumeTrue
import org.junit.Before
import org.junit.FixMethodOrder
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.junit.runners.MethodSorters
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode
import java.io.File

/**
 * Renders the README images from the real UI with demo data.
 * Run:  ./gradlew testDebugUnitTest -Pscreenshots --tests "*ScreenshotTest*"
 */
@RunWith(AndroidJUnit4::class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = [34], qualifiers = "en-rUS-w393dp-h852dp-xxhdpi")
@FixMethodOrder(MethodSorters.NAME_ASCENDING)
class ScreenshotTest {

    @get:Rule val compose = createComposeRule()

    private val app: TaskunjaApp get() = ApplicationProvider.getApplicationContext()
    private val out = File("../docs/screenshots").apply { mkdirs() }

    @Before
    fun setUp() {
        assumeTrue("Run with -Pscreenshots", System.getProperty("screenshots") == "true")
        shadowOf(app).grantPermissions(Manifest.permission.POST_NOTIFICATIONS)
        app.container.apiProvider.forceOffline = true
    }

    private fun launch(theme: ThemeMode = ThemeMode.LIGHT) {
        runBlocking { DemoData.seed(app.container, theme) }
        val vm = MainViewModel(app)
        compose.setContent {
            val settings by vm.settings.collectAsState()
            TaskunjaTheme(settings) {
                TaskunjaNavHost(vm, 0L, {}, null, {})
            }
        }
        compose.waitForIdle()
    }

    private fun shot(name: String) {
        compose.waitForIdle()
        Thread.sleep(400) // let background coroutines (offline failures) settle
        compose.waitForIdle()
        captureScreenRoboImage(File(out, "$name.png").path)
    }

    @Test fun a1_today() {
        launch()
        shot("today")
    }

    @Test fun a2_today_dark() {
        launch(ThemeMode.DARK)
        shot("today_dark")
    }

    @Test fun a3_upcoming() {
        launch()
        compose.onNodeWithText("Upcoming").performClick()
        shot("upcoming")
    }

    @Test fun a4_projects() {
        launch()
        compose.onNodeWithText("Projects").performClick()
        shot("projects")
    }

    @Test fun a5_task_detail() {
        launch()
        compose.onAllNodesWithText("Prepare quarterly report")[0].performClick()
        shot("task_detail")
    }

    @Test fun a6_quick_add() {
        launch()
        compose.onNodeWithContentDescription("New task").performClick()
        compose.waitForIdle()
        compose.onNode(hasSetTextAction()).performTextClearance()
        compose.onNode(hasSetTextAction()).performTextInput("Call Anna tomorrow 6pm *errands +Home !3")
        shot("quick_add")
    }

    @Test fun a7_settings() {
        launch(ThemeMode.DARK)
        compose.onNodeWithContentDescription("Settings").performClick()
        shot("settings_dark")
    }

    // ---- Widgets -------------------------------------------------------------------------

    @OptIn(ExperimentalGlanceApi::class)
    private fun renderWidget(widget: GlanceAppWidget, w: Dp, h: Dp, state: Any? = null): Bitmap = runBlocking {
        val rv = widget.compose(app, size = DpSize(w, h), state = state)
        val density = app.resources.displayMetrics.density
        val pw = (w.value * density).toInt()
        val ph = (h.value * density).toInt()
        // Attach to a real window so collection widgets (ListView) create their rows.
        val activity = org.robolectric.Robolectric.buildActivity(androidx.activity.ComponentActivity::class.java).setup().get()
        val parent = FrameLayout(activity)
        activity.setContentView(parent)
        val view = rv.apply(activity, parent)
        parent.addView(view, FrameLayout.LayoutParams(pw, ph))
        repeat(3) {
            parent.measure(View.MeasureSpec.makeMeasureSpec(pw, View.MeasureSpec.EXACTLY), View.MeasureSpec.makeMeasureSpec(ph, View.MeasureSpec.EXACTLY))
            parent.layout(0, 0, pw, ph)
            shadowOf(android.os.Looper.getMainLooper()).idle()
        }
        // Robolectric does not apply collection adapters, so inflate the rows Glance generated ourselves.
        expandCollections(rv, view, activity)
        repeat(2) {
            parent.measure(View.MeasureSpec.makeMeasureSpec(pw, View.MeasureSpec.EXACTLY), View.MeasureSpec.makeMeasureSpec(ph, View.MeasureSpec.EXACTLY))
            parent.layout(0, 0, pw, ph)
            shadowOf(android.os.Looper.getMainLooper()).idle()
        }
        Bitmap.createBitmap(pw, ph, Bitmap.Config.ARGB_8888).also { view.draw(Canvas(it)) }
    }

    private fun field(obj: Any, name: String): Any? {
        var c: Class<*>? = obj.javaClass
        while (c != null) {
            runCatching { return c.getDeclaredField(name).apply { isAccessible = true }.get(obj) }
            c = c.superclass
        }
        return null
    }

    /** Collects (viewId, items) of every collection adapter action in [rv] and its nested RemoteViews. */
    private fun collections(rv: android.widget.RemoteViews, out: MutableList<Pair<Int, android.widget.RemoteViews.RemoteCollectionItems>>) {
        @Suppress("UNCHECKED_CAST")
        val actions = field(rv, "mActions") as? List<Any> ?: return
        for (a in actions) {
            if (a.javaClass.simpleName == "SetRemoteCollectionItemListAdapterAction") {
                val id = (field(a, "mViewId") ?: field(a, "viewId")) as? Int ?: continue
                val items = (field(a, "mItems") ?: field(a, "items")) as? android.widget.RemoteViews.RemoteCollectionItems ?: continue
                out += id to items
            }
            a.javaClass.declaredFields.filter { !it.name.startsWith("this$") }.forEach { f ->
                f.isAccessible = true
                (f.get(a) as? android.widget.RemoteViews)?.let { collections(it, out) }
            }
        }
    }

    private fun expandCollections(rv: android.widget.RemoteViews, root: View, ctx: android.content.Context) {
        val found = mutableListOf<Pair<Int, android.widget.RemoteViews.RemoteCollectionItems>>()
        collections(rv, found)
        for ((id, items) in found) {
            val list = root.findViewById<View>(id) as? android.widget.AbsListView ?: continue
            val group = list.parent as android.view.ViewGroup
            val index = group.indexOfChild(list)
            val column = android.widget.LinearLayout(ctx).apply { orientation = android.widget.LinearLayout.VERTICAL }
            for (i in 0 until items.itemCount) column.addView(items.getItemView(i).apply(ctx, column))
            group.removeViewAt(index)
            group.addView(column, index, list.layoutParams)
        }
    }

    @Test fun b1_widgets() {
        runBlocking { DemoData.seed(app.container) }
        val list = renderWidget(
            TaskListWidget(), 330.dp, 330.dp,
            mutablePreferencesOf(WidgetKeys.mode to "today", WidgetKeys.includeNoDate to true),
        )
        val compact = renderWidget(
            TaskListWidget(), 330.dp, 200.dp,
            mutablePreferencesOf(WidgetKeys.mode to "upcoming", WidgetKeys.compact to true, WidgetKeys.opacity to 85),
        )
        val count = renderWidget(CountWidget(), 110.dp, 110.dp)
        val quick = renderWidget(QuickAddWidget(), 200.dp, 56.dp)
        list.captureRoboImage(File(out, "widget_list.png").path)

        compose.setContent {
            Box(
                Modifier.fillMaxSize().background(
                    Brush.linearGradient(listOf(Color(0xFF1E1B4B), Color(0xFF6D28D9), Color(0xFFDB2777)))
                ).padding(horizontal = 24.dp, vertical = 40.dp),
            ) {
                Column(verticalArrangement = Arrangement.spacedBy(20.dp)) {
                    Img(list, 330.dp, 330.dp)
                    Row(horizontalArrangement = Arrangement.spacedBy(20.dp), verticalAlignment = Alignment.CenterVertically) {
                        Img(count, 110.dp, 110.dp)
                        Img(quick, 200.dp, 56.dp)
                    }
                    Img(compact, 330.dp, 200.dp)
                }
            }
        }
        shot("widgets")
    }

    @Composable
    private fun Img(b: Bitmap, w: Dp, h: Dp) {
        // Launchers on Android 12+ round widget corners; mirror that here.
        Image(b.asImageBitmap(), null, Modifier.size(w, h).clip(RoundedCornerShape(minOf(24.dp, h / 2))))
    }

    // ---- Hero banner ---------------------------------------------------------------------

    @Test
    @Config(qualifiers = "en-rUS-w1280dp-h640dp-mdpi")
    fun c1_hero() {
        fun load(name: String) = BitmapFactory.decodeFile(File(out, "$name.png").path)?.asImageBitmap()
        val today = load("today")
        val detail = load("task_detail")
        val widgets = load("widgets")
        val dark = load("today_dark")
        assumeTrue("Render the screens first", today != null && detail != null && widgets != null && dark != null)
        compose.setContent {
            Box(
                Modifier.fillMaxSize().background(
                    Brush.linearGradient(listOf(Color(0xFF312E81), Color(0xFF6D28D9), Color(0xFFC026D3)))
                ),
            ) {
                Column(Modifier.align(Alignment.CenterStart).padding(start = 64.dp).width(420.dp)) {
                    AppLogo(size = 112)
                    Spacer(Modifier.height(28.dp))
                    Text("Taskunja", color = Color.White, fontSize = 64.sp, fontWeight = FontWeight.Bold)
                    Text(
                        "A fast, beautiful Android app for your Vikunja tasks",
                        color = Color.White.copy(alpha = 0.9f), fontSize = 24.sp, lineHeight = 32.sp,
                    )
                    Spacer(Modifier.height(24.dp))
                    Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        listOf("Offline first", "Widgets", "Material You", "8 languages").forEach {
                            Text(
                                it, color = Color.White, fontSize = 15.sp,
                                modifier = Modifier.clip(RoundedCornerShape(50)).background(Color.White.copy(alpha = 0.18f))
                                    .padding(horizontal = 12.dp, vertical = 6.dp),
                            )
                        }
                    }
                }
                Box(Modifier.align(Alignment.CenterEnd).padding(end = 40.dp).size(width = 720.dp, height = 640.dp)) {
                    Phone(dark!!, Modifier.align(Alignment.CenterStart).offset(x = 0.dp, y = 40.dp), 230.dp)
                    Phone(widgets!!, Modifier.align(Alignment.CenterEnd).offset(x = 0.dp, y = 40.dp), 230.dp)
                    Phone(detail!!, Modifier.align(Alignment.Center).offset(x = 120.dp, y = 10.dp), 250.dp)
                    Phone(today!!, Modifier.align(Alignment.Center).offset(x = -90.dp, y = -10.dp), 270.dp)
                }
            }
        }
        compose.waitForIdle()
        captureScreenRoboImage(File("../docs/hero.png").path)
    }

    @Composable
    private fun Phone(img: androidx.compose.ui.graphics.ImageBitmap, modifier: Modifier, width: Dp) {
        val height = width * (852f / 393f)
        Box(
            modifier
                .size(width, height)
                .shadow(24.dp, RoundedCornerShape(width * 0.13f))
                .clip(RoundedCornerShape(width * 0.13f))
                .background(Color(0xFF0B0B0F))
                .border(1.dp, Color.White.copy(alpha = 0.25f), RoundedCornerShape(width * 0.13f))
                .padding(width * 0.03f),
        ) {
            Image(
                img, null,
                contentScale = ContentScale.Crop,
                modifier = Modifier.fillMaxSize().clip(RoundedCornerShape(width * 0.105f)),
            )
        }
    }
}
