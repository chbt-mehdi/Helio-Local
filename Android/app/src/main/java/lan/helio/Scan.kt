@file:Suppress("DEPRECATION")
package lan.helio
import android.app.Activity
import android.content.Intent
import android.hardware.Camera
import android.os.Bundle
import android.graphics.*
import android.view.*
import android.widget.*
import com.google.zxing.*
import com.google.zxing.common.HybridBinarizer
import com.google.zxing.qrcode.QRCodeReader
import java.util.concurrent.Executors

class Scan:Activity(), SurfaceHolder.Callback {
    private var cam:Camera?=null
    private val worker=Executors.newSingleThreadExecutor()
    private lateinit var view:SurfaceView
    override fun onCreate(b:Bundle?){
        super.onCreate(b)
        window.addFlags(WindowManager.LayoutParams.FLAG_SECURE)
        view=SurfaceView(this)
        setContentView(view)
        view.holder.addCallback(this)
        addContentView(object:View(this){
            val brush=Paint(Paint.ANTI_ALIAS_FLAG)
            override fun onDraw(c:Canvas){
                val x=width/2f;val y=height/2f;val r=minOf(width,height)*0.36f
                brush.style=Paint.Style.FILL;brush.color=0x92080D15.toInt()
                c.drawRect(0f,0f,width.toFloat(),y-r,brush)
                c.drawRect(0f,y+r,width.toFloat(),height.toFloat(),brush)
                c.drawRect(0f,y-r,x-r,y+r,brush)
                c.drawRect(x+r,y-r,width.toFloat(),y+r,brush)
                brush.style=Paint.Style.STROKE;brush.color=ink(lime);brush.strokeWidth=dp(3).toFloat();brush.strokeCap=Paint.Cap.ROUND
                for(i in listOf(-1,1))for(j in listOf(-1,1)){
                    val a=x+i*r;val b=y+j*r
                    c.drawLine(a,b,a-i*r*.23f,b,brush);c.drawLine(a,b,a,b-j*r*.23f,brush)
                }
            }
        },FrameLayout.LayoutParams(-1,-1))
        addContentView(TextView(this).apply{
            text="Centre le QR de ton PC";textSize=18f;gravity=Gravity.CENTER;setTextColor(ink("F3F7FF"));setPadding(dp(10),dp(44),dp(10),dp(14))
        },FrameLayout.LayoutParams(-1,-2))
        val back=Button(this).apply{
            text="Annuler";isAllCaps=false;setTextColor(ink(lime));background=shape("E01B2532")
            setOnClickListener{finish()}
        }
        addContentView(back,FrameLayout.LayoutParams(dp(140),dp(50),Gravity.BOTTOM or Gravity.CENTER_HORIZONTAL).apply{bottomMargin=dp(48)})
    }
    override fun onResume(){super.onResume();if(view.holder.surface.isValid)openCamera()}
    override fun onPause(){release();super.onPause()}
    override fun onDestroy(){worker.shutdown();super.onDestroy()}
    override fun surfaceDestroyed(h:SurfaceHolder){release()}
    override fun surfaceChanged(h:SurfaceHolder,f:Int,w:Int,t:Int){}
    override fun surfaceCreated(h:SurfaceHolder){openCamera()}
    private fun release(){val c=cam;cam=null;runCatching{c?.stopPreview()};c?.release()}
    private fun openCamera(){
        if(cam!=null)return
        try {
            val c=Camera.open();cam=c
            val p=c.parameters
            val size=p.supportedPreviewSizes.minByOrNull{kotlin.math.abs(it.width-1280)+kotlin.math.abs(it.height-720)}!!
            p.setPreviewSize(size.width,size.height)
            if("continuous-picture" in p.supportedFocusModes)p.focusMode="continuous-picture"
            c.parameters=p;c.setDisplayOrientation(90);c.setPreviewDisplay(view.holder)
            c.startPreview();frame(c,size.width,size.height)
        }catch(e:Exception){release();Toast.makeText(this,"Caméra indisponible",Toast.LENGTH_LONG).show();finish()}
    }
    private fun frame(c:Camera,w:Int,h:Int){
        if(cam!==c)return
        c.setOneShotPreviewCallback { bytes,_->
            if(cam===c)worker.execute {
                val text=runCatching {
                    val y=PlanarYUVLuminanceSource(bytes,w,h,0,0,w,h,false)
                    QRCodeReader().decode(BinaryBitmap(HybridBinarizer(y))).text
                }.getOrNull()
                runOnUiThread {
                    if(cam===c){
                        if(text!=null && text.startsWith("HELIO2|") && text.length<170){
                            release();setResult(RESULT_OK,Intent().putExtra("qr",text));finish()
                        }else view.postDelayed({frame(c,w,h)},160)
                    }
                }
            }
        }
    }
}
