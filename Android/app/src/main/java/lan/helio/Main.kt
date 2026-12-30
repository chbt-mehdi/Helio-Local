package lan.helio

import android.app.Activity
import android.content.Intent
import android.graphics.Color
import android.net.*
import android.os.Bundle
import android.widget.*
import android.view.*
import androidx.health.connect.client.*
import androidx.health.connect.client.permission.HealthPermission
import androidx.health.connect.client.records.*
import androidx.health.connect.client.records.Record
import androidx.health.connect.client.records.metadata.DataOrigin
import androidx.health.connect.client.request.ReadRecordsRequest
import androidx.health.connect.client.time.TimeRangeFilter
import kotlinx.coroutines.*
import org.json.JSONArray
import java.io.*
import java.net.*
import java.security.MessageDigest
import java.security.cert.X509Certificate
import java.time.Instant
import javax.net.ssl.*
import kotlin.reflect.KClass

class Main: Activity() {
    private val scope = CoroutineScope(SupervisorJob()+Dispatchers.IO)
    private val rights = setOf(HeartRateRecord::class, SleepSessionRecord::class,
        OxygenSaturationRecord::class,HeartRateVariabilityRmssdRecord::class,
        RestingHeartRateRecord::class,RespiratoryRateRecord::class,StepsRecord::class,
        DistanceRecord::class,ActiveCaloriesBurnedRecord::class,TotalCaloriesBurnedRecord::class,
        Vo2MaxRecord::class,ExerciseSessionRecord::class).map {
        HealthPermission.getReadPermission(it)
    }.toSet()
    private val contract by lazy { PermissionController.createRequestPermissionResultContract() }
    private lateinit var status:TextView
    private lateinit var send:Button
    private var generation=0
    private var job:Job?=null
    private var prepared:ByteArray?=null
    @Volatile private var active:Socket?=null
    private var phase=""
    private fun progress(id:Int,msg:String){
        runOnUiThread {if(id==generation){phase=msg;status.text=msg}}
    }
    private val prefs by lazy { getSharedPreferences("pc", MODE_PRIVATE) }
    private lateinit var info:TextView
    private lateinit var testButton:Button
    private val listener=android.content.SharedPreferences.OnSharedPreferenceChangeListener{_,k->
        if(::testButton.isInitialized && (k=="attempt" || k=="trial" || k=="last" || k=="link"))refresh()
    }
    private lateinit var autoButton:Button
    private lateinit var now:Button
    private var hoursSelected=1
    private val background=HealthPermission.PERMISSION_READ_HEALTH_DATA_IN_BACKGROUND
    private lateinit var headline:TextView
    private lateinit var badge:TextView
    private lateinit var access:TextView
    private lateinit var cadence:TextView
    private lateinit var previewBox:LinearLayout
    private lateinit var details:LinearLayout
    private lateinit var detailToggle:TextView
    private lateinit var loading:ProgressBar
    private fun expandDetails(open:Boolean){
        details.visibility=if(open)View.VISIBLE else View.GONE
        detailToggle.text=if(open)"Aperçu de l’envoi    −" else "Aperçu de l’envoi    ＋"
    }
    private fun transferring(on:Boolean){
        loading.visibility=if(on)View.VISIBLE else View.GONE
        listOf(now,scan,weekButton,forgetButton).forEach{it.isEnabled=!on;it.alpha=if(on)0.55f else 1f}
    }
    private lateinit var results:TextView
    private lateinit var echo:TextView
    private lateinit var attempts:TextView
    private lateinit var weekButton:Button
    private lateinit var ask:Button
    private lateinit var scan:Button
    private lateinit var forgetButton:Button
    private lateinit var recent:LinearLayout
    private lateinit var art:Devices
    private var grantsCount=-1
    private fun readAccess(){
        scope.launch {
            val count=runCatching{HealthConnectClient.getOrCreate(this@Main).permissionController.getGrantedPermissions().intersect(rights).size}.getOrDefault(-1)
            withContext(Dispatchers.Main){grantsCount=count;refresh()}
        }
    }
    private fun refresh(){
        val paired=prefs.contains("link")
        val mode=prefs.getInt("interval",0)
        fun show(v:View,on:Boolean){v.visibility=if(on)View.VISIBLE else View.GONE}
        val freq=when(mode){0->"Manuelle";-1->"À l’ouverture";15,30->"$mode min";else->"$mode h"}
        cadence.text=freq
        access.text=when(grantsCount){-1->"Vérifier";0->"À autoriser";else->"$grantsCount / 12 accès"}
        val allowed=grantsCount>0
        art.paired=paired;art.invalidate()
        badge.text=if(paired)"●   PC ASSOCIÉ" else "CONFIGURATION"
        headline.text=when{!allowed->"Accès aux mesures";!paired->"Associe ton PC";else->"Mon PC Windows"}
        info.text=when{
            !allowed->"Choisis les mesures Zepp à partager avec ton PC."
            !paired->"Sur le PC, ouvre Réglages puis Associer par QR. Scanne uniquement ton propre écran."
            else->prefs.getString("last",null)?:"Premier transfert en attente"
        }
        show(ask,!allowed);show(scan,!paired);show(now,paired);show(weekButton,paired)
        attempts.text=if(!paired)"Associe un PC pour choisir la fréquence." else listOfNotNull(freq,if(mode>0)prefs.getString("attempt",null) else null,if(mode>0)prefs.getString("trial",null) else null).joinToString("\n")
        show(testButton,mode>0&&paired);show(forgetButton,paired)
        if(!paired||!allowed){recent.visibility=View.GONE;previewBox.removeAllViews();results.text=""}
        if(::desk.isInitialized){desk.isEnabled=paired;if(!paired)desk.isChecked=false}
        now.isEnabled=paired && loading.visibility!=View.VISIBLE
        autoButton.isEnabled=paired
        autoButton.text=if(mode==0)"Activer la synchronisation auto" else "Modifier la fréquence"
    }
    private fun enable(n:Int){
        try{schedule(this,n);refresh();status.text=if(n==0)"Automatisation arrêtée." else "Mode enregistré."}
        catch(e:Exception){status.text="Planification refusée • "+e.javaClass.simpleName}
    }
    private fun camera(){
        if(checkSelfPermission(android.Manifest.permission.CAMERA)!=0)
            requestPermissions(arrayOf(android.Manifest.permission.CAMERA),77)
        else startActivityForResult(Intent(this,Scan::class.java),78)
    }
    override fun onRequestPermissionsResult(n:Int,names:Array<out String>,grants:IntArray){
        super.onRequestPermissionsResult(n,names,grants)
        if(n==77){if(grants.firstOrNull()==0)camera() else status.text="Autorise la caméra pour scanner le QR."}
    }
    private var skipAuto=false
    private var front=false
    private lateinit var desk:CheckBox
    private lateinit var five:CheckBox
    private lateinit var deskInfo:TextView
    private var watching:Job?=null
    private fun watch(){
        watching?.cancel()
        if(!front || !desk.isChecked || !prefs.contains("link")){
            deskInfo.text="Mode bureau inactif • l’appli doit rester affichée."
            return
        }
        deskInfo.text="Contact du PC…"
        watching=scope.launch{
            var next=android.os.SystemClock.elapsedRealtime()+300000L
            while(isActive){
                val signal=runCatching{desktopRequest(this@Main)}
                ensureActive()
                withContext(Dispatchers.Main){
                    deskInfo.text=if(signal.isSuccess)"PC joignable • demandes toutes les 15 s" else "PC indisponible • vérifie la réception"
                    val t=android.os.SystemClock.elapsedRealtime()
                    if(front && job?.isActive!=true && (signal.getOrDefault(false) || (five.isChecked && t>=next && signal.isSuccess))){
                        next=t+300000L
                        perform(short=signal.getOrDefault(false)==false)
                    }
                }
                delay(15000L)
            }
        }
    }
    override fun onStop(){if(::details.isInitialized)expandDetails(false);front=false;watching?.cancel();super.onStop()}
    override fun onResume(){super.onResume()
        if(::testButton.isInitialized){
            refresh();readAccess()
            if(!front && prefs.getInt("interval",0)==-1 && prefs.contains("link") && !skipAuto)
                now.post{if(front && !isFinishing && prefs.getInt("interval",0)==-1)perform()}
            skipAuto=false;front=true;watch()
        }}
    private fun perform(qr:String?=null,week:Boolean=false,short:Boolean=false){
        if(job?.isActive==true)return
        transferring(true)
        expandDetails(false)
        recent.visibility=View.GONE
        previewBox.removeAllViews()
        var readings=emptyMap<String,Reading>()
        status.text=if(qr==null)"Lecture de Zepp…" else "Association sécurisée…"
        job=scope.launch {
            val message=try{
                withTimeout(155000L){
                    if(qr!=null){associate(this@Main,qr);"PC associé. Touche Synchroniser maintenant."}
                    else sync(this@Main,false,week,short,preview={readings=it}){m->runOnUiThread{status.text=m}}
                }
            }catch(e:Exception){failure(e)}
            runOnUiThread{
                if(isDestroyed)return@runOnUiThread
                transferring(false)
                refresh()
                if(message.startsWith("Reçu sur le PC") && prefs.contains("link") && grantsCount>0){
                    previewBox.displaySnapshot(readings)
                    results.text=message.substringAfter("\n",message);recent.visibility=View.VISIBLE
                    status.text=message.substringBefore("\n")
                }else status.text=message
                if(qr!=null){recent.visibility=View.GONE;watch()}
            }
        }
    }
    override fun onCreate(b:Bundle?) {
        super.onCreate(b)
        val scroll=ScrollView(this).apply{
            isFillViewport=true;setBackgroundColor(ink("0C0F15"))
            setOnApplyWindowInsetsListener { v,i->
                val bars=i.getInsets(android.view.WindowInsets.Type.systemBars() or android.view.WindowInsets.Type.displayCutout())
                v.setPadding(bars.left,bars.top,bars.right,bars.bottom);i
            }
        }
        window.setDecorFitsSystemWindows(false)
        window.statusBarColor=Color.TRANSPARENT;window.navigationBarColor=ink("0C0F15")
        val page=LinearLayout(this).apply { orientation=LinearLayout.VERTICAL;setPadding(dp(18),dp(18),dp(18),dp(30)) }
        scroll.addView(page);setContentView(scroll)
        val header=page.group(horiz=true)
        header.add(ImageView(this).apply{setImageDrawable(applicationInfo.loadIcon(packageManager))},0,40,40)
        header.words("  Helio",24,"F6FAFF",strong=true,weight=1f)
        header.add(TextView(this).apply{text="  LOCAL  ";textSize=12f;letterSpacing=0.12f;setTextColor(ink(lime));background=shape("202E26");setPadding(dp(5),dp(7),dp(5),dp(7))},w=-2)
        if(intent.action!=Intent.ACTION_MAIN){
            page.words("Confidentialité",25,"FFFFFF",28,true)
            page.words("Helio lit les mesures Zepp autorisées dans Santé Connect pour les envoyer par Wi-Fi au PC associé. La lecture en arrière-plan sert aux envois planifiés. Le QR est lu sur ce téléphone. Helio affiche un aperçu temporaire en mémoire, sans enregistrer les mesures sur le téléphone. Tu peux révoquer les accès dans Santé Connect et oublier le PC dans Réglages.",16,muted,16)
            return
        }
        if(HealthConnectClient.getSdkStatus(this)!=HealthConnectClient.SDK_AVAILABLE){
            page.words("Santé Connect indisponible. Vérifie son installation et sa mise à jour.",16,"FFB492",24); return
        }
        val nav=page.group(20,4,"191F29",horiz=true)
        val homeTab=nav.action("Transfert",top=0,weight=1f)
        val prefsTab=nav.action("Réglages",top=0,weight=1f)
        val home=page.group()
        val options=page.group()
        fun choose(settings:Boolean){
            home.visibility=if(settings)View.GONE else View.VISIBLE
            options.visibility=if(settings)View.VISIBLE else View.GONE
            listOf(homeTab,prefsTab).forEachIndexed{i,b->
                val selected=(i==1)==settings
                b.isSelected=selected;b.background=shape(if(selected)"323F43" else "00000000")
                b.setTextColor(ink(if(selected)lime else muted))
            }
            scroll.post{scroll.scrollTo(0,0)}
        }
        homeTab.setOnClickListener{choose(false)};prefsTab.setOnClickListener{choose(true)}
        choose(false)
        val card=home.group(18,19,"203438","171E2A")
        badge=card.words("",12,lime,strong=true)
        art=Devices(this);card.add(art,8,-1,92)
        headline=card.words("",23,"FAFCFF",6,true)
        info=card.words("",14,muted,5)
        loading=ProgressBar(this,null,android.R.attr.progressBarStyleHorizontal).apply{
            isIndeterminate=true
            indeterminateTintList=android.content.res.ColorStateList.valueOf(ink(lime))
            visibility=View.GONE
        }
        card.add(loading,10,-1,7)
        now=card.action("Synchroniser maintenant",true,16)
        ask=card.action("Autoriser Santé Connect",true,16)
        scan=card.action("Scanner le QR du PC",false,10)
        now.setOnClickListener{perform()}
        fun authorize(){
            try {startActivityForResult(contract.createIntent(this@Main,rights),42)}
            catch(e:Exception){status.text="Ouvre Santé Connect → Autorisations des applis → Helio Glass."}
        }
        ask.setOnClickListener{authorize()}
        scan.setOnClickListener{if(job?.isActive!=true)camera()}
        status=card.words("",14,lime,10)
        status.accessibilityLiveRegion=View.ACCESSIBILITY_LIVE_REGION_POLITE
        status.addTextChangedListener(object:android.text.TextWatcher{
            override fun beforeTextChanged(s:CharSequence?,start:Int,count:Int,after:Int){}
            override fun onTextChanged(s:CharSequence?,start:Int,before:Int,count:Int){
                status.visibility=if(s.isNullOrEmpty())View.GONE else View.VISIBLE
                if(options.visibility==View.VISIBLE&&::echo.isInitialized)echo.text=s
            }
            override fun afterTextChanged(s:android.text.Editable?){}
        })
        status.text=""
        val tiles=home.group(14,horiz=true)
        val source=tiles.group(0,13,"202A3C","191E2B",weight=1f)
        source.words("Santé Connect",13,"ACBEFF")
        access=source.words("Vérification…",16,"F4F6FA",7,true)
        source.isClickable=true;source.setOnClickListener{authorize()}
        val pace=tiles.group(0,13,"25253A","1A1D29",weight=1f,left=10)
        pace.words("Fréquence",13,"C8B8FF")
        cadence=pace.words("Manuelle",16,"F4F6FA",7,true)
        pace.setOnClickListener{choose(true)}
        recent=home.group(14,16,"1A202C","161B24")
        detailToggle=recent.words("",16,"F5F8FF",strong=true)
        details=recent.group()
        previewBox=details.group()
        results=details.words("",14,muted,10)
        expandDetails(false)
        recent.setOnClickListener{expandDetails(details.visibility!=View.VISIBLE)}
        recent.visibility=View.GONE
        weekButton=home.action("Importer les 7 derniers jours",top=14)
        weekButton.setOnClickListener{if(prefs.contains("link"))perform(week=true)}
        home.words("Wi-Fi local  ·  TLS 1.3",13,"89DEC8",18,true).gravity=Gravity.CENTER
        home.words("Helio Glass 1.0  ·  Aperçu en mémoire uniquement.",13,muted,4).gravity=Gravity.CENTER
        echo=options.words("",14,lime,8)
        val scheduleBox=options.group(12,16,"212638","171D28")
        scheduleBox.words("Synchronisation",19,"F7F9FF",strong=true)
        attempts=scheduleBox.words("",14,muted,6)
        autoButton=scheduleBox.action("Choisir la fréquence")
        testButton=scheduleBox.action("Tester dans une minute")
        testButton.setOnClickListener{
            status.text=runCatching{trial(this@Main)}.getOrDefault("Test refusé par Android. Vérifie la programmation.")
            refresh()
        }
        val desktop=options.group(14,16,"1B3032","181F2A")
        desktop.words("Mode bureau",19,"F7F9FF",strong=true)
        desk=desktop.check("Autoriser Actualiser depuis le PC")
        five=desktop.check("Envoyer toutes les 5 minutes")
        five.isEnabled=false
        deskInfo=desktop.words("",13,muted,6)
        desk.setOnCheckedChangeListener{_,v->
            five.isEnabled=v;if(!v)five.isChecked=false;watch()
        }
        five.setOnCheckedChangeListener{_,_->watch()}
        val linkBox=options.group(14,16,"1F2531","161B24")
        linkBox.words("Accès et appareils",19,"F7F9FF",strong=true)
        linkBox.action("Autorisations Santé Connect").setOnClickListener{authorize()}
        linkBox.action("Scanner un nouveau QR").setOnClickListener{if(job?.isActive!=true)camera()}
        forgetButton=linkBox.action("Oublier le PC").apply{setTextColor(ink("FF98A4"))}
        val box=options.group(14,14,"181F29")
        fun label(t:String,s:Float=16f)=box.words(t,s.toInt(),muted,8)
        fun field(h:String,v:String)=EditText(this).apply {
            hint=h;setText(v);isSingleLine=true;inputType=android.text.InputType.TYPE_CLASS_TEXT or
              android.text.InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS;isSaveEnabled=false;box.add(this,8)
        }
        prefs.registerOnSharedPreferenceChangeListener(listener)
        autoButton.setOnClickListener{
            run{
                val hc=HealthConnectClient.getOrCreate(this)
                val available=hc.features.getFeatureStatus(HealthConnectFeatures.FEATURE_READ_HEALTH_DATA_IN_BACKGROUND)==HealthConnectFeatures.FEATURE_STATUS_AVAILABLE
                val options=if(available)arrayOf("Toutes les 30 minutes","Toutes les 15 minutes","Toutes les heures","Toutes les 3 heures","À l’ouverture de Helio") else arrayOf("À l’ouverture de Helio")
                android.app.AlertDialog.Builder(this).setTitle(if(available)"Fréquence souhaitée" else "Lecture en arrière-plan indisponible").setItems(options+"Manuelle · arrêter les envois auto"){_,i->
                    if(i==options.size)enable(0)
                    else if(!available || i==4)enable(-1)
                    else{
                        hoursSelected=listOf(30,15,1,3)[i]
                        scope.launch {
                            val allowed=runCatching{background in hc.permissionController.getGrantedPermissions()}.getOrDefault(false)
                            runOnUiThread{
                                if(allowed)enable(hoursSelected)
                                else runCatching{startActivityForResult(contract.createIntent(this@Main,setOf(background)),79)}.onFailure{status.text="Autorisation indisponible."}
                            }
                        }
                    }
                }.show()
            }
        }
        forgetButton.setOnClickListener{
            android.app.AlertDialog.Builder(this@Main).setMessage("Arrêter les envois et oublier le PC ?").setPositiveButton("Oublier"){_,_->
                job?.cancel();schedule(this@Main,0);prefs.edit().remove("link").remove("last").remove("pin").remove("ip").apply();refresh();status.text="PC oublié."
            }.setNegativeButton("Annuler",null).show()
        }
        refresh()
        val toggle=box.action("Mode manuel",top=0)
        val firstManual=box.childCount
        val quick=box.check("Test rapide · 2 h au lieu de 48 h")
        val prepare=box.action("Préparer les données")
        val summary=label("Lecture locale uniquement. Laisse le PC en attente.",14f)

        status.setTextColor(Color.parseColor("#5DE6BF"))
        val cancel=box.action("Annuler")
        label("3   Envoi au PC",19f)
        val ip=field("Adresse IPv4 du PC",prefs.getString("ip","")!!)
        val pin=field("Empreinte du PC (24 caractères)",prefs.getString("pin","")!!)
        val counter=label("",14f)
        pin.addTextChangedListener(object:android.text.TextWatcher{
            override fun beforeTextChanged(x:CharSequence?,i:Int,j:Int,k:Int){}
            override fun onTextChanged(x:CharSequence?,i:Int,j:Int,k:Int){}
            override fun afterTextChanged(x:android.text.Editable?){counter.text="Empreinte • "+x.toString().count{!it.isWhitespace()}+" / 24"}
        })
        val code=field("Code temporaire (6 chiffres)","")
        code.inputType=android.text.InputType.TYPE_CLASS_NUMBER
        send=box.action("Envoyer par Wi-Fi",true).apply{isEnabled=false}
        fun manual(show:Boolean){
            for(i in firstManual until box.childCount)box.getChildAt(i).visibility=if(show && box.getChildAt(i)!==cancel)android.view.View.VISIBLE else android.view.View.GONE
            toggle.text=if(show)"Masquer le mode avec code" else "Afficher le mode avec code à 6 chiffres"
        }
        manual(false)
        toggle.setOnClickListener{if(job?.isActive!=true)manual(quick.visibility!=android.view.View.VISIBLE)}
        fun busy(b:Boolean){
            prepare.isEnabled=!b;quick.isEnabled=!b
            send.isEnabled=!b && prepared!=null
            cancel.visibility=if(b)android.view.View.VISIBLE else android.view.View.GONE
            if(b)window.addFlags(android.view.WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
            else window.clearFlags(android.view.WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        }
        fun stop(msg:String){
            generation++;job?.cancel()
            active?.let{sock->scope.launch {runCatching{sock.close()}}}
            busy(false);status.text=msg
        }
        cancel.setOnClickListener{stop("Opération annulée.")}
        fun launchStep(limit:Long,block:suspend (Int)->String){
            val id=++generation
            busy(true)
            status.postDelayed({if(generation==id)stop("Délai dépassé • "+phase+". Réessaie en test rapide.")},limit)
            job=scope.launch {
                val msg=try{block(id)}
                    catch(e:TimeoutCancellationException){"Délai dépassé • "+phase}
                    catch(e:CancellationException){return@launch}
                    catch(e:SSLException){"Échec TLS. Vérifie l’empreinte et rouvre la réception."}
                    catch(e:IllegalArgumentException){e.message?.takeIf{it.length<120}?:"Vérifie la saisie."}
                    catch(e:SecurityException){"Accès refusé • "+phase+". Vérifie les autorisations."}
                    catch(e:Exception){"Échec • "+phase+" ("+e.javaClass.simpleName+")"}
                runOnUiThread {if(generation==id){generation++;status.text=msg;busy(false)}}
            }
        }
        prepare.setOnClickListener {
            if(job?.isActive==true)return@setOnClickListener
            prepared=null;summary.text="";code.setText("")
            val hours=if(quick.isChecked)2 else 48
            launchStep(150000L){id->
                progress(id,"Vérification des autorisations Santé Connect")
                val hc=HealthConnectClient.getOrCreate(this@Main)
                val granted=withTimeout(12000L){hc.permissionController.getGrantedPermissions()}
                require(granted.intersect(rights).isNotEmpty()){"Appuie sur Autoriser la lecture, puis accorde au moins un droit."}
                val rows=read(hc,granted,hours,{progress(id,it)}){note->runOnUiThread{if(id==generation)summary.text=note}}
                val data=rows.toString().toByteArray()
                require(data.size<=8388608){"Volume trop élevé. Utilise le test rapide."}
                if(rows.length()==0)"Aucune entrée récupérée. Vérifie le détail ci-dessus et la synchronisation de Zepp."
                else {
                    runOnUiThread {if(id==generation)prepared=data}
                    "Prêt • "+rows.length()+" entrées. Ouvre maintenant la réception sur le PC."
                }
            }
        }
        send.setOnClickListener {
            if(job?.isActive==true)return@setOnClickListener
            val data=prepared?:return@setOnClickListener
            val host=ip.text.toString().trim()
            val hash=pin.text.toString().filterNot{it.isWhitespace()}.uppercase()
            val otp=code.text.toString()
            if(!hash.matches(Regex("[A-F0-9]{24}"))||!otp.matches(Regex("[0-9]{6}"))){
                status.text="Empreinte de 24 caractères et code à 6 chiffres requis.";return@setOnClickListener }
            code.setText("")
            launchStep(25000L){id->
                progress(id,"Connexion Wi-Fi au PC")
                push(host,hash,otp,data,id)
                prefs.edit().putString("ip",host).putString("pin",hash).apply()
                runOnUiThread {if(id==generation)prepared=null}
                "Réception confirmée sur le PC."
            }
        }

    }
    @Deprecated("Activity result")
    override fun onActivityResult(request:Int,result:Int,data:Intent?) {
        super.onActivityResult(request,result,data)
        if(request==78)skipAuto=true
        if(request==78 && result==RESULT_OK){
            val raw=data?.getStringExtra("qr")?:return
            val address=raw.split('|').getOrNull(1)?:return
            if(!address.matches(Regex("[0-9.]{7,15}")))return
            android.app.AlertDialog.Builder(this).setMessage("Associer ce PC ($address) ? Vérifie cette adresse sur ton écran Windows.").setPositiveButton("Associer"){_,_->perform(raw)}.setNegativeButton("Annuler",null).show()
        }
        if(request==79){
            if(background in contract.parseResult(result,data))enable(hoursSelected)
            else status.text="Lecture en arrière-plan refusée. Tu peux choisir le mode à l’ouverture."
        }
        if(request==42)status.text="Autorisations accordées • ${contract.parseResult(result,data).size} / 12"
    }
    override fun onDestroy(){prefs.unregisterOnSharedPreferenceChangeListener(listener);generation++;active?.let{runCatching{it.close()}};scope.cancel();prepared=null;super.onDestroy()}

    private fun push(host:String,pin:String,otp:String,body:ByteArray,id:Int){
        require(host.matches(Regex("[0-9]{1,3}(\\.[0-9]{1,3}){3}")) && host.split(".").all{it.toInt()<=255 && it.toInt().toString()==it}){"IPv4 incorrecte"}
        val addr=InetAddress.getByName(host)
        require(addr.isSiteLocalAddress){"Adresse privée requise"}
        val cm=getSystemService(ConnectivityManager::class.java)
        val net=cm.activeNetwork
        require(net!=null && cm.getNetworkCapabilities(net)?.hasTransport(NetworkCapabilities.TRANSPORT_WIFI)==true){"Utilise le Wi-Fi local sans VPN"}
        net.socketFactory.createSocket().use { socket->
            active=socket
            try {transfer(socket,addr,host,pin,otp,body){progress(id,it)}}
            finally {if(active===socket)active=null}
        }
    }
}
