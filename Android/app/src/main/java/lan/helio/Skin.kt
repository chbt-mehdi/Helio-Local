package lan.helio

import android.content.Context
import android.graphics.*
import android.graphics.drawable.*
import android.view.*
import android.widget.*
import android.content.res.ColorStateList
import kotlin.math.roundToInt

fun ink(c:String)=Color.parseColor("#"+c)
const val lime="C5F58B"
const val muted="ADB8CA"
fun Context.dp(v:Int)=(v*resources.displayMetrics.density).roundToInt()
fun Context.shape(a:String,b:String=a,r:Int=18,line:String="00000000")=
    GradientDrawable(GradientDrawable.Orientation.TL_BR,intArrayOf(ink(a),ink(b))).apply{
        cornerRadius=dp(r).toFloat();setStroke(dp(1),ink(line))
    }
fun LinearLayout.add(v:View,top:Int=0,w:Int=-1,h:Int=-2,weight:Float=0f,left:Int=0){
    addView(v,LinearLayout.LayoutParams(if(w>0)context.dp(w) else w,if(h>0)context.dp(h) else h,weight).apply{
        topMargin=context.dp(top);leftMargin=context.dp(left)
    })
}
fun LinearLayout.group(top:Int=0,pad:Int=0,a:String="",b:String=a,horiz:Boolean=false,weight:Float=0f,left:Int=0)=LinearLayout(context).also{
    it.orientation=if(horiz)LinearLayout.HORIZONTAL else LinearLayout.VERTICAL
    if(horiz)it.gravity=Gravity.CENTER_VERTICAL
    val p=context.dp(pad);it.setPadding(p,p,p,p)
    if(a!="")it.background=context.shape(a,b,22,"18FFFFFF")
    add(it,top,if(weight>0)0 else -1,-2,weight,left)
}
fun LinearLayout.words(t:String,size:Int=14,c:String=muted,top:Int=0,strong:Boolean=false,weight:Float=0f)=TextView(context).also{
    it.text=t;it.textSize=size.toFloat();it.setTextColor(ink(c))
    it.typeface=Typeface.create(if(strong)"sans-serif-medium" else "sans-serif",Typeface.NORMAL)
    it.setLineSpacing(context.dp(2).toFloat(),1f)
    add(it,top,if(weight>0)0 else -1,-2,weight)
}
fun LinearLayout.action(t:String,primary:Boolean=false,top:Int=10,weight:Float=0f)=Button(context).also{
    it.text=t;it.isAllCaps=false;it.textSize=15f;it.minWidth=0;it.minimumWidth=0
    it.typeface=Typeface.create("sans-serif-medium",Typeface.NORMAL)
    it.setPadding(context.dp(10),context.dp(12),context.dp(10),context.dp(12))
    it.stateListAnimator=null
    it.setTextColor(ColorStateList(arrayOf(intArrayOf(-android.R.attr.state_enabled),intArrayOf()),intArrayOf(ink("8490A2"),ink(if(primary)"11200F" else "F1F5FA"))))
    val bg=StateListDrawable()
    bg.addState(intArrayOf(-android.R.attr.state_enabled),context.shape("1C232D",r=16))
    bg.addState(intArrayOf(),if(primary)context.shape("D1FF9F","A4E995",16) else context.shape("29313E","222A36",16,"12FFFFFF"))
    it.background=RippleDrawable(ColorStateList.valueOf(0x36FFFFFF),bg,null)
    add(it,top,if(weight>0)0 else -1,-2,weight)
}
fun LinearLayout.check(t:String)=CheckBox(context).also{
    it.text=t;it.textSize=15f;it.buttonTintList=ColorStateList.valueOf(ink(lime));it.setPadding(context.dp(6),0,0,0);it.minimumHeight=context.dp(48);add(it,4)
}
class Devices(c:Context):View(c){
    var paired=false
    private val pen=Paint(Paint.ANTI_ALIAS_FLAG)
    override fun onDraw(canvas:Canvas){
        val factor=minOf(width/300f,height/90f)
        canvas.translate((width-300*factor)/2,(height-90*factor)/2);canvas.scale(factor,factor)
        fun stroke(col:String,size:Float=1.8f){pen.color=ink(col);pen.strokeWidth=size;pen.style=Paint.Style.STROKE;pen.strokeCap=Paint.Cap.ROUND;pen.strokeJoin=Paint.Join.ROUND}
        fun dot(x:Float,y:Float,r:Float,col:String){pen.style=Paint.Style.FILL;pen.color=ink(col);canvas.drawCircle(x,y,r,pen)}
        val hue=if(paired)lime else "97BCFF"
        for(i in 1..3){
            stroke("1522FDDD",1f)
            canvas.drawCircle(150f,45f,13f*i,pen)
        }
        stroke("93B0D8",2f);canvas.drawRoundRect(34f,12f,70f,78f,8f,8f,pen)
        canvas.drawLine(47f,19f,57f,19f,pen);canvas.drawLine(48f,71f,56f,71f,pen)
        stroke(lime);canvas.drawPath(Path().apply{moveTo(41f,46f);lineTo(47f,46f);lineTo(51f,36f);lineTo(54f,54f);lineTo(58f,44f);lineTo(63f,44f)},pen)
        for(x in 82..122 step 10)dot(x.toFloat(),45f,1.6f,"84B5BDCF")
        for(x in 178..208 step 10)dot(x.toFloat(),45f,1.6f,"84B5BDCF")
        dot(150f,45f,21f,"163635");stroke(hue,2.4f)
        for(r in listOf(10f,16f))canvas.drawArc(150-r,53-r,150+r,53+r,227f,86f,false,pen)
        dot(150f,51f,2.5f,hue)
        stroke("B2C7E8",2f);canvas.drawRoundRect(219f,20f,285f,64f,6f,6f,pen)
        canvas.drawLine(252f,64f,252f,72f,pen);canvas.drawLine(240f,72f,264f,72f,pen)
        stroke(hue,2.5f)
        if(paired)canvas.drawPath(Path().apply{moveTo(243f,42f);lineTo(250f,49f);lineTo(262f,35f)},pen)
        else for(x in listOf(243f,254f))for(y in listOf(33f,44f))canvas.drawRect(x,y,x+7,y+7,pen)
    }
}
