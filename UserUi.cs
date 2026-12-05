using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Text;
using System.Drawing;
using System.Windows.Forms;

internal sealed class UserUi
{
    internal static readonly string[] Codes={"de","en","zh-CN","hi","es","ar","fr","bn","pt","ru","id"};
    internal static readonly string[] Names={"Deutsch","English","简体中文","हिन्दी","Español","العربية","Français","বাংলা","Português","Русский","Bahasa Indonesia"};
    internal int Index;
    internal bool CheckUpdates;
    internal bool Rtl { get {return Index==5;} }
    internal CultureInfo Culture {get {return CultureInfo.GetCultureInfo(Codes[Index]);} }
    static string PathFor(string settings){return Path.Combine(Path.GetDirectoryName(settings),"ui-settings.txt");}
    internal static UserUi Read(string settings)
    {
        var result=new UserUi();
        try{
            string path=PathFor(settings);
            if(!File.Exists(path) || new FileInfo(path).Length>256)return result;
            var lines=File.ReadAllLines(path);
            if(lines.Length!=2)return result;
            result.Index=Math.Max(0,Array.IndexOf(Codes,lines[0]));result.CheckUpdates=lines[1]=="1";
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return result;
    }
    internal void Save(string settings)
    {
        string path=PathFor(settings),tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        try{
            File.WriteAllLines(tmp,new[]{Codes[Index],CheckUpdates?"1":"0"},new UTF8Encoding(false));
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal string T(string key,params object[] args)
    {
        string format=Strings[key][Index];
        return args.Length==0?format:String.Format(Culture,format,args);
    }
    internal static bool Check()
    {
        foreach(var row in Strings){
            if(row.Value.Length!=Codes.Length)return false;
            for(int i=0;i<row.Value.Length;i++){
                string value=row.Value[i];
                if(String.IsNullOrWhiteSpace(value))return false;
                for(int n=0;n<3;n++)if(row.Value[0].Contains("{"+n+"}")!=value.Contains("{"+n+"}"))return false;
            }
        }
        var state=new UserUi();
        return state.T("language")=="Sprache" && (state.Index=5)==5 && state.Rtl &&
            state.T("repeat",1,2,"0:10").Contains("0:10") && state.T("update")!="Auf Updates prüfen" && (state.Index=10)==10 && !state.Rtl && state.T("language")=="Bahasa" && state.T("update")=="Periksa pembaruan";
    }
    internal DialogResult Dialog(IWin32Window owner,string title,string message,bool question=false)
    {
        using(var form=new Form{Text=title,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,ClientSize=new Size(490,200),RightToLeft=Rtl?RightToLeft.Yes:RightToLeft.No,
            RightToLeftLayout=Rtl,Font=SystemFonts.MessageBoxFont}){
            var body=new Label{Text=message,AutoSize=false,Bounds=new Rectangle(16,16,458,132)};
            var accept=new Button{Text=T(question?"yes":"ok"),DialogResult=DialogResult.OK,Bounds=new Rectangle(278,155,94,32)};
            form.Controls.AddRange(new Control[]{body,accept});form.AcceptButton=accept;
            if(question){
                var cancel=new Button{Text=T("no"),DialogResult=DialogResult.Cancel,Bounds=new Rectangle(380,155,94,32)};
                form.Controls.Add(cancel);form.CancelButton=cancel;
            }else form.CancelButton=accept;
            return form.ShowDialog(owner);
        }
    }
    static readonly Dictionary<string,string[]> Strings=new Dictionary<string,string[]>{
        {"device",new[]{"Wiedergabegerät","Playback device","播放设备","प्लेबैक डिवाइस","Dispositivo de reproducción","جهاز التشغيل","Périphérique de lecture","প্লেব্যাক ডিভাইস","Dispositivo de reprodução","Устройство воспроизведения","Perangkat pemutaran"}},
        {"mode",new[]{"Modus","Mode","模式","मोड","Modo","الوضع","Mode","মোড","Modo","Режим","Mode"}},
        {"silence",new[]{"Stille bis zum ersten Ton","Silence before first tone","首次提示音前的静默时间","पहली ध्वनि तक मौन","Silencio antes del primer tono","الصمت قبل النغمة الأولى","Silence avant le premier son","প্রথম টোনের আগে নীরবতা","Silêncio antes do primeiro tom","Тишина до первого сигнала","Jeda hening sebelum nada pertama"}},
        {"gap",new[]{"Abstand zwischen Tönen","Interval between tones","提示音间隔","ध्वनियों का अंतराल","Intervalo entre tonos","الفاصل بين النغمات","Intervalle entre les sons","টোনের মধ্যবর্তী সময়","Intervalo entre tons","Интервал между сигналами","Jarak antar nada"}},
        {"tones",new[]{"Töne pro Stillephase","Tones per quiet period","每段静默的提示音数","प्रति मौन अवधि ध्वनियाँ","Tonos por período de silencio","عدد النغمات في فترة الصمت","Sons par période de silence","প্রতি নীরব পর্বে টোন","Tons por período de silêncio","Сигналов за период тишины","Nada per periode hening"}},
        {"once",new[]{"1 = keine Wiederholung","1 = no repeat","1 = 不重复","1 = दोहराव नहीं","1 = sin repetición","١ = دون تكرار","1 = sans répétition","১ = পুনরাবৃত্তি নেই","1 = sem repetição","1 = без повторов","1 = tanpa pengulangan"}},
        {"length",new[]{"Tondauer","Tone duration","提示音时长","ध्वनि की अवधि","Duración del tono","مدة النغمة","Durée du son","টোনের দৈর্ঘ্য","Duração do tom","Длительность сигнала","Durasi nada"}},
        {"volume",new[]{"Tonpegel","Tone level","提示音音量","ध्वनि का स्तर","Nivel del tono","مستوى النغمة","Niveau du son","টোনের মাত্রা","Nível do tom","Уровень сигнала","Volume nada"}},
        {"pct",new[]{"% des Testsignals","% of test signal","测试信号的百分比","परीक्षण संकेत का %","% de señal de prueba","٪ من إشارة الاختبار","% du signal de test","পরীক্ষা সংকেতের %","% do sinal de teste","% тестового сигнала","% dari sinyal uji"}},
        {"min",new[]{"Min.","Min.","分","मि.","Min.","دق.","Min.","মি.","Min.","Мин.","Men."}},
        {"sec",new[]{"Sek.","Sec.","秒","से.","Seg.","ث.","Sec.","সে.","Seg.","Сек.","Det."}},
        {"seconds",new[]{"Sekunden","Seconds","秒","सेकंड","Segundos","ثوانٍ","Secondes","সেকেন্ড","Segundos","Секунды","Detik"}},
        {"autostart",new[]{"Mit Windows starten (bei Anmeldung)","Start with Windows at sign-in","登录 Windows 时启动","Windows में साइन-इन पर शुरू करें","Iniciar al entrar en Windows","التشغيل عند تسجيل الدخول إلى Windows","Démarrer à la connexion Windows","Windows-এ সাইন ইন করলে চালু করুন","Iniciar ao entrar no Windows","Запускать при входе в Windows","Jalankan saat masuk ke Windows"}},
        {"autorun",new[]{"Überwachung beim Öffnen starten","Start monitoring when opened","打开时开始监测","खोलते ही निगरानी शुरू करें","Iniciar supervisión al abrir","بدء المراقبة عند الفتح","Lancer la surveillance à l’ouverture","খুললেই পর্যবেক্ষণ শুরু করুন","Iniciar monitoramento ao abrir","Начинать мониторинг при открытии","Mulai pemantauan saat aplikasi dibuka"}},
        {"mintray",new[]{"In den Infobereich minimieren","Minimize to the notification area","最小化到通知区域","सूचना क्षेत्र में छोटा करें","Minimizar al área de notificación","التصغير إلى منطقة الإعلام","Réduire dans la zone de notification","বিজ্ঞপ্তি এলাকায় মিনিমাইজ করুন","Minimizar para a área de notificação","Сворачивать в область уведомлений","Minimalkan ke area notifikasi"}},
        {"start",new[]{"Start","Start","开始","शुरू करें","Iniciar","بدء","Démarrer","শুরু","Iniciar","Запустить","Mulai"}},
        {"stop",new[]{"Stopp","Stop","停止","रोकें","Detener","إيقاف","Arrêter","থামান","Parar","Остановить","Hentikan"}},
        {"test",new[]{"Ton testen","Test tone","测试提示音","ध्वनि जाँचें","Probar tono","اختبار النغمة","Tester le son","টোন পরীক্ষা","Testar tom","Проверить сигнал","Uji nada"}},
        {"update",new[]{"Auf Updates prüfen","Check for updates","检查更新","अपडेट जाँचें","Buscar actualizaciones","التحقق من التحديثات","Rechercher des mises à jour","আপডেট খুঁজুন","Buscar atualizações","Проверить обновления","Periksa pembaruan"}},
        {"autoupdate",new[]{"Beim Öffnen nach Updates suchen","Check for updates at launch","启动时检查更新","खोलते समय अपडेट जाँचें","Buscar actualizaciones al iniciar","التحقق من التحديثات عند التشغيل","Rechercher les mises à jour au démarrage","চালুর সময় আপডেট খুঁজুন","Buscar atualizações ao iniciar","Проверять обновления при запуске","Periksa pembaruan saat aplikasi dibuka"}},
        {"show",new[]{"Fenster anzeigen","Show window","显示窗口","विंडो दिखाएँ","Mostrar ventana","إظهار النافذة","Afficher la fenêtre","উইন্ডো দেখান","Mostrar janela","Показать окно","Tampilkan jendela"}},
        {"exit",new[]{"Beenden","Exit","退出","बंद करें","Salir","خروج","Quitter","প্রস্থান","Sair","Выход","Keluar"}},
        {"limited",new[]{"Bei Stille · begrenzt verlängern","On silence · limited extension","静默时 · 有限延长","मौन पर · सीमित अवधि बढ़ाएँ","En silencio · prolongación limitada","عند الصمت · تمديد محدود","En silence · prolongation limitée","নীরবতায় · সীমিত সময় বাড়ান","No silêncio · extensão limitada","При тишине · ограниченное продление","Saat hening · perpanjangan terbatas"}},
        {"continuous",new[]{"Dauerbetrieb · Ton wiederholen","Continuous · repeat tone","持续运行 · 重复提示音","लगातार · ध्वनि दोहराएँ","Continuo · repetir tono","مستمر · تكرار النغمة","Continu · répéter le son","অবিরত · টোন পুনরাবৃত্তি","Contínuo · repetir tom","Непрерывно · повторять сигнал","Berkelanjutan · ulangi nada"}},
        {"choose",new[]{"Gerät auswählen","Select a device","选择设备","डिवाइस चुनें","Seleccionar dispositivo","اختر جهازًا","Choisir un périphérique","ডিভাইস বেছে নিন","Selecionar dispositivo","Выберите устройство","Pilih perangkat"}},
        {"missing",new[]{"Gespeichertes Gerät nicht verbunden","Saved device is disconnected","已保存的设备未连接","सहेजा डिवाइस जुड़ा नहीं है","Dispositivo guardado desconectado","الجهاز المحفوظ غير متصل","Périphérique enregistré déconnecté","সংরক্ষিত ডিভাইস সংযুক্ত নয়","Dispositivo salvo desconectado","Сохранённое устройство отключено","Perangkat tersimpan tidak tersambung"}},
        {"unavailable",new[]{"Wiedergabegeräte nicht verfügbar","Playback devices unavailable","播放设备不可用","प्लेबैक डिवाइस उपलब्ध नहीं हैं","Dispositivos de reproducción no disponibles","أجهزة التشغيل غير متوفرة","Périphériques de lecture indisponibles","প্লেব্যাক ডিভাইস নেই","Dispositivos de reprodução indisponíveis","Устройства воспроизведения недоступны","Perangkat pemutaran tidak tersedia"}},
        {"ready",new[]{"Bereit. Kein automatischer Ton vor Start.","Ready. No automatic tone before Start.","就绪。开始前不会自动播放提示音。","तैयार। शुरू करने से पहले ध्वनि अपने आप नहीं बजेगी।","Listo. No sonará ningún tono antes de iniciar.","جاهز. لن تُشغَّل نغمة تلقائيًا قبل البدء.","Prêt. Aucun son automatique avant le démarrage.","প্রস্তুত। শুরু করার আগে স্বয়ংক্রিয় টোন বাজবে না।","Pronto. Sem tom automático antes de iniciar.","Готово. До запуска автоматический сигнал не прозвучит.","Siap. Tidak ada nada otomatis sebelum dimulai."}},
        {"readytest",new[]{"Bereit. Du kannst die Ausgabe mit „Ton testen“ prüfen.","Ready. Use Test tone to check the output.","就绪。可用“测试提示音”检查输出。","तैयार। आउटपुट की जाँच के लिए ध्वनि जाँचें चुनें।","Listo. Usa Probar tono para verificar la salida.","جاهز. استخدم اختبار النغمة لفحص المخرج.","Prêt. Testez le son pour vérifier la sortie.","প্রস্তুত। আউটপুট যাচাই করতে টোন পরীক্ষা করুন।","Pronto. Use Testar tom para verificar a saída.","Готово. Проверьте выход кнопкой проверки сигнала.","Siap. Gunakan Uji nada untuk memeriksa keluaran."}},
        {"oldstartup",new[]{"Autostart zeigt auf eine andere Version. Häkchen setzen, um auf diese Version umzustellen.","Windows startup points to another version. Enable it here to switch.","Windows 启动指向其他版本。在此启用即可切换。","Windows स्टार्टअप दूसरे संस्करण पर है। बदलने के लिए यहाँ चालू करें।","El inicio de Windows apunta a otra versión. Actívalo aquí para cambiarla.","بدء Windows يشير إلى إصدار آخر. فعّل الخيار هنا للتبديل.","Le démarrage Windows pointe vers une autre version. Activez cette option pour basculer.","Windows শুরুর লিঙ্কে অন্য সংস্করণ আছে। বদলাতে এখানে চালু করুন।","A inicialização do Windows aponta para outra versão. Ative aqui para trocar.","Автозапуск Windows указывает на другую версию. Включите здесь, чтобы сменить её.","Windows menjalankan versi lain saat masuk. Aktifkan opsi ini untuk beralih."}},
        {"readstartup",new[]{"Windows-Autostart konnte nicht gelesen werden.","Could not read Windows startup settings.","无法读取 Windows 启动设置。","Windows स्टार्टअप सेटिंग पढ़ी नहीं जा सकी।","No se pudo leer el inicio de Windows.","تعذرت قراءة إعدادات بدء Windows.","Impossible de lire le démarrage Windows.","Windows শুরুর সেটিং পড়া যায়নি।","Não foi possível ler a inicialização do Windows.","Не удалось прочитать параметры автозапуска Windows.","Setelan mulai otomatis Windows tidak dapat dibaca."}},
        {"writestartup",new[]{"Windows-Autostart konnte nicht geändert werden.","Could not change Windows startup settings.","无法更改 Windows 启动设置。","Windows स्टार्टअप सेटिंग बदली नहीं जा सकी।","No se pudo cambiar el inicio de Windows.","تعذر تغيير إعدادات بدء Windows.","Impossible de modifier le démarrage Windows.","Windows শুরুর সেটিং বদলানো যায়নি।","Não foi possível alterar a inicialização do Windows.","Не удалось изменить параметры автозапуска Windows.","Setelan mulai otomatis Windows tidak dapat diubah."}},
        {"readsettings",new[]{"Gespeicherte Einstellungen konnten nicht geladen werden.","Could not load saved settings.","无法加载已保存的设置。","सहेजी सेटिंग लोड नहीं हुईं।","No se pudo cargar la configuración guardada.","تعذر تحميل الإعدادات المحفوظة.","Impossible de charger les paramètres enregistrés.","সংরক্ষিত সেটিং লোড হয়নি।","Não foi possível carregar as configurações salvas.","Не удалось загрузить сохранённые настройки.","Setelan tersimpan tidak dapat dimuat."}},
        {"writesettings",new[]{"Einstellungen konnten nicht gespeichert werden.","Could not save settings.","无法保存设置。","सेटिंग सहेजी नहीं जा सकीं।","No se pudo guardar la configuración.","تعذر حفظ الإعدادات.","Impossible d’enregistrer les paramètres.","সেটিং সংরক্ষণ করা যায়নি।","Não foi possível salvar as configurações.","Не удалось сохранить настройки.","Setelan tidak dapat disimpan."}},
        {"stopped",new[]{"Gestoppt.","Stopped.","已停止。","रुका हुआ।","Detenido.","متوقف.","Arrêté.","থামানো হয়েছে।","Parado.","Остановлено.","Dihentikan."}},
        {"active",new[]{"Aktiv","Active","运行中","सक्रिय","Activo","نشط","Actif","সক্রিয়","Ativo","Активно","Aktif"}},
        {"off",new[]{"Aus","Off","关闭","बंद","Desactivado","متوقف","Désactivé","বন্ধ","Desativado","Выключено","Nonaktif"}},
        {"manual",new[]{"Manueller Test","Manual test","手动测试","मैन्युअल जाँच","Prueba manual","اختبار يدوي","Test manuel","ম্যানুয়াল পরীক্ষা","Teste manual","Ручная проверка","Uji manual"}},
        {"disconnected",new[]{"Wiedergabegerät getrennt. Neu verbinden und erneut Start drücken.","Playback device disconnected. Reconnect it and press Start.","播放设备已断开。重新连接后按“开始”。","प्लेबैक डिवाइस कट गया। फिर जोड़कर शुरू करें।","Dispositivo desconectado. Reconéctalo y pulsa Iniciar.","انقطع اتصال جهاز التشغيل. أعد توصيله واضغط بدء.","Périphérique déconnecté. Reconnectez-le et cliquez sur Démarrer.","প্লেব্যাক ডিভাইস বিচ্ছিন্ন। ফের সংযোগ দিয়ে শুরু করুন।","Dispositivo desconectado. Reconecte e clique em Iniciar.","Устройство отключено. Подключите его и нажмите «Запустить».","Perangkat pemutaran terputus. Sambungkan kembali dan klik Mulai."}},
        {"shortsilence",new[]{"Die Stille vor dem ersten Ton muss mindestens 5 Sekunden dauern.","Silence before the first tone must last at least 5 seconds.","首次提示音前须静默至少 5 秒。","पहली ध्वनि से पहले कम से कम 5 सेकंड मौन ज़रूरी है।","El silencio inicial debe durar al menos 5 segundos.","يجب أن يدوم الصمت قبل أول نغمة ٥ ثوانٍ على الأقل.","Le silence initial doit durer au moins 5 secondes.","প্রথম টোনের আগে অন্তত ৫ সেকেন্ড নীরবতা দরকার।","O silêncio inicial deve durar pelo menos 5 segundos.","До первого сигнала нужно не менее 5 секунд тишины.","Jeda hening sebelum nada pertama harus minimal 5 detik."}},
        {"shortgap",new[]{"Der Abstand muss mindestens 5 Sekunden betragen und länger als der Ton sein.","The interval must be at least 5 seconds and longer than the tone.","间隔须至少为 5 秒，且比提示音长。","अंतराल कम से कम 5 सेकंड और ध्वनि से लंबा होना चाहिए।","El intervalo debe durar al menos 5 segundos y superar la duración del tono.","يجب أن يكون الفاصل ٥ ثوانٍ على الأقل وأطول من النغمة.","L’intervalle doit durer au moins 5 secondes et dépasser la durée du son.","বিরতি অন্তত ৫ সেকেন্ড এবং টোনের চেয়ে দীর্ঘ হতে হবে।","O intervalo deve ter pelo menos 5 segundos e superar a duração do tom.","Интервал должен быть не меньше 5 секунд и дольше сигнала.","Jarak antar nada minimal 5 detik dan harus lebih lama daripada durasi nada."}},
        {"monitoring",new[]{"Überwachung aktiv. Neuer Ton vom PC startet die Stillemessung neu.","Monitoring. New PC audio restarts silence detection.","正在监测。新的电脑声音会重置静默检测。","निगरानी चालू। पीसी की नई आवाज़ मौन माप फिर शुरू करती है।","Supervisión activa. El audio del PC reinicia la detección de silencio.","المراقبة نشطة. يعيد صوت الكمبيوتر بدء رصد الصمت.","Surveillance active. Le son du PC relance la détection du silence.","পর্যবেক্ষণ চলছে। পিসির নতুন শব্দ নীরবতার হিসাব পুনরায় শুরু করে।","Monitoramento ativo. Novo áudio do PC reinicia a medição do silêncio.","Мониторинг активен. Новый звук ПК сбрасывает отсчёт тишины.","Pemantauan aktif. Suara baru dari PC memulai ulang penghitungan waktu hening."}},
        {"continuouson",new[]{"Dauerbetrieb ist aktiv.","Continuous mode is active.","持续模式已启动。","लगातार मोड सक्रिय है।","Modo continuo activo.","الوضع المستمر نشط.","Mode continu actif.","অবিরত মোড চালু।","Modo contínuo ativo.","Непрерывный режим активен.","Mode berkelanjutan aktif."}},
        {"deviceerror",new[]{"Der gewählte Audioausgang konnte nicht verwendet werden.","Could not use the selected audio output.","无法使用所选音频输出。","चुना ऑडियो आउटपुट इस्तेमाल नहीं हो सका।","No se pudo usar la salida de audio elegida.","تعذر استخدام مخرج الصوت المحدد.","Impossible d’utiliser la sortie audio choisie.","নির্বাচিত অডিও আউটপুট ব্যবহার করা যায়নি।","Não foi possível usar a saída de áudio selecionada.","Не удалось использовать выбранный аудиовыход.","Keluaran audio yang dipilih tidak dapat digunakan."}},
        {"playing",new[]{"Spielt {0} s bei {1} %.","Playing for {0} s at {1}%.","以 {1}% 播放 {0} 秒。","{1}% पर {0} सेकंड बज रहा है।","Reproduciendo {0} s al {1} %.","تشغيل لمدة {0} ثانية بمستوى {1}٪.","Lecture : {0} s à {1} %.","{1}% মাত্রায় {0} সেকেন্ড বাজছে।","Reproduzindo por {0} s a {1}%.","Воспроизведение {0} с с уровнем {1}%.","Memutar nada selama {0} dtk pada {1}%."}},
        {"last",new[]{"Letztes Signal: {0}.","Last tone: {0}.","上次提示音：{0}。","पिछली ध्वनि: {0}।","Último tono: {0}.","آخر نغمة: {0}.","Dernier son : {0}.","শেষ টোন: {0}।","Último tom: {0}.","Последний сигнал: {0}.","Nada terakhir: {0}."}},
        {"next",new[]{"Dauerbetrieb · nächster Ton in {0}","Continuous · next tone in {0}","持续模式 · 下次提示音：{0}","लगातार · अगली ध्वनि {0} में","Continuo · próximo tono en {0}","مستمر · النغمة التالية بعد {0}","Continu · prochain son dans {0}","অবিরত · পরের টোন {0} পরে","Contínuo · próximo tom em {0}","Непрерывно · до сигнала {0}","Berkelanjutan · nada berikutnya dalam {0}"}},
        {"wait",new[]{"Ton erkannt · warte auf Stille","Audio detected · waiting for silence","检测到声音 · 等待静默","ध्वनि मिली · मौन का इंतज़ार","Audio detectado · esperando silencio","تم رصد صوت · في انتظار الصمت","Son détecté · attente du silence","শব্দ শনাক্ত · নীরবতার অপেক্ষা","Áudio detectado · aguardando silêncio","Звук обнаружен · ожидание тишины","Suara terdeteksi · menunggu hening"}},
        {"first",new[]{"1/2 · Überbrückungston in {0}","1/2 · keep-alive tone in {0}","1/2 · 保持唤醒提示音：{0}","1/2 · सक्रिय रखने की ध्वनि {0} में","1/2 · tono de mantenimiento en {0}","١/٢ · نغمة إبقاء التشغيل بعد {0}","1/2 · son de maintien dans {0}","১/২ · সচল রাখার টোন {0} পরে","1/2 · tom de manutenção em {0}","1/2 · сигнал поддержания через {0}","1/2 · nada penjaga aktif dalam {0}"}},
        {"repeat",new[]{"Ton {0} von {1} in {2}","Tone {0} of {1} in {2}","第 {0}/{1} 个提示音：{2}","{1} में से ध्वनि {0}, {2} में","Tono {0} de {1} en {2}","النغمة {0} من {1} بعد {2}","Son {0} sur {1} dans {2}","{1}টির মধ্যে {0} নম্বর টোন {2} পরে","Tom {0} de {1} em {2}","Сигнал {0} из {1} через {2}","Nada {0} dari {1} dalam {2}"}},
        {"after",new[]{"2/2 · Nachlauf {0} · kein weiterer Ton","2/2 · remaining {0} · no more tones","2/2 · 剩余 {0} · 无更多提示音","2/2 · शेष {0} · और ध्वनि नहीं","2/2 · quedan {0} · sin más tonos","٢/٢ · المتبقي {0} · لا نغمات أخرى","2/2 · reste {0} · aucun autre son","২/২ · অবশিষ্ট {0} · আর টোন নেই","2/2 · restam {0} · sem mais tons","2/2 · осталось {0} · больше нет сигналов","2/2 · tersisa {0} · tidak ada nada berikutnya"}},
        {"done",new[]{"Fertig · warte auf neuen Ton","Done · waiting for new audio","完成 · 等待新声音","पूरा · नई आवाज़ का इंतज़ार","Listo · esperando nuevo audio","انتهى · في انتظار صوت جديد","Terminé · attente d’un nouveau son","শেষ · নতুন শব্দের অপেক্ষা","Concluído · aguardando novo áudio","Готово · ожидание нового звука","Selesai · menunggu suara baru"}},
        {"updates",new[]{"Updates","Updates","更新","अपडेट","Actualizaciones","التحديثات","Mises à jour","আপডেট","Atualizações","Обновления","Pembaruan"}},
        {"norelease",new[]{"Auf GitHub ist noch kein Release verfügbar.","No release is available on GitHub yet.","GitHub 上还没有发行版。","GitHub पर अभी कोई रिलीज़ नहीं है।","Aún no hay una versión publicada en GitHub.","لا يوجد إصدار متاح على GitHub بعد.","Aucune version n’est disponible sur GitHub pour le moment.","GitHub-এ এখনও কোনো রিলিজ নেই।","Ainda não há uma versão no GitHub.","На GitHub ещё нет релиза.","Belum ada rilis yang tersedia di GitHub."}},
        {"uptodate",new[]{"Du hast bereits die aktuelle Version ({0}).","You already have the latest version ({0}).","已安装最新版本（{0}）。","आपके पास नवीनतम संस्करण ({0}) है।","Ya tienes la última versión ({0}).","لديك أحدث إصدار ({0}).","Vous avez déjà la dernière version ({0}).","সর্বশেষ সংস্করণ ({0}) ইতিমধ্যে আছে।","Você já tem a versão mais recente ({0}).","У вас уже последняя версия ({0}).","Anda sudah menggunakan versi terbaru ({0})."}},
        {"updateavailable",new[]{"Update verfügbar","Update available","有可用更新","अपडेट उपलब्ध है","Actualización disponible","تحديث متاح","Mise à jour disponible","আপডেট পাওয়া গেছে","Atualização disponível","Доступно обновление","Pembaruan tersedia"}},
        {"download",new[]{"Version {0} ist verfügbar. Download im Browser öffnen?\n\nZum Aktualisieren die App beenden und die alte EXE am selben Ort ersetzen.","Version {0} is available. Open the download in your browser?\n\nTo update, close the app and replace the old EXE in the same folder.","版本 {0} 已可用。是否在浏览器中打开下载？\n\n更新时请关闭应用，并在原文件夹中替换旧 EXE。","संस्करण {0} उपलब्ध है। ब्राउज़र में डाउनलोड खोलें?\n\nअपडेट के लिए ऐप बंद करें और उसी फ़ोल्डर में पुरानी EXE बदलें।","La versión {0} está disponible. ¿Abrir la descarga en el navegador?\n\nCierra la app y sustituye el EXE anterior en la misma carpeta.","الإصدار {0} متاح. هل تريد فتح التنزيل في المتصفح؟\n\nللتحديث، أغلق التطبيق واستبدل ملف EXE القديم في المجلد نفسه.","La version {0} est disponible. Ouvrir le téléchargement dans le navigateur ?\n\nPour mettre à jour, fermez l’application et remplacez l’ancien EXE au même endroit.","সংস্করণ {0} পাওয়া গেছে। ব্রাউজারে ডাউনলোড খুলবেন?\n\nআপডেটের জন্য অ্যাপ বন্ধ করে একই ফোল্ডারে পুরোনো EXE বদলান।","A versão {0} está disponível. Abrir o download no navegador?\n\nPara atualizar, feche o app e substitua o EXE antigo na mesma pasta.","Доступна версия {0}. Открыть загрузку в браузере?\n\nДля обновления закройте приложение и замените старый EXE в той же папке.","Versi {0} tersedia. Buka unduhan di peramban?\n\nUntuk memperbarui, tutup aplikasi dan ganti EXE lama di folder yang sama."}},
        {"updateerror",new[]{"GitHub konnte nicht geprüft werden. Bitte später erneut versuchen.","Could not check GitHub. Try again later.","无法检查 GitHub。请稍后重试。","GitHub की जाँच नहीं हुई। बाद में फिर कोशिश करें।","No se pudo consultar GitHub. Inténtalo más tarde.","تعذر التحقق من GitHub. أعد المحاولة لاحقًا.","Impossible de consulter GitHub. Réessayez plus tard.","GitHub পরীক্ষা করা গেল না। পরে আবার চেষ্টা করুন।","Não foi possível consultar o GitHub. Tente novamente mais tarde.","Не удалось проверить GitHub. Попробуйте позже.","Pemeriksaan GitHub gagal. Coba lagi nanti."}},
        {"design",new[]{"Design","Theme","主题","थीम","Tema","المظهر","Thème","থিম","Tema","Тема","Tema"}},
        {"themeactive",new[]{"Aktives Design","Active theme","当前主题","सक्रिय थीम","Tema activo","المظهر النشط","Thème actif","সক্রিয় থিম","Tema ativo","Активная тема","Tema aktif"}},
        {"themeimport",new[]{"Design laden","Import theme","导入主题","थीम आयात करें","Importar tema","استيراد مظهر","Importer un thème","থিম আমদানি","Importar tema","Импортировать тему","Impor tema"}},
        {"themeremove",new[]{"Importiertes Design entfernen","Remove imported theme","移除导入的主题","आयातित थीम हटाएँ","Quitar tema importado","إزالة المظهر المستورد","Supprimer le thème importé","আমদানি করা থিম সরান","Remover tema importado","Удалить импортированную тему","Hapus tema impor"}},
        {"system",new[]{"System","System","跟随系统","सिस्टम","Sistema","النظام","Système","সিস্টেম","Sistema","Системная","Sistem"}},
        {"light",new[]{"Hell","Light","浅色","हल्का","Claro","فاتح","Clair","হালকা","Claro","Светлая","Terang"}},
        {"dark",new[]{"Dunkel","Dark","深色","गहरा","Oscuro","داكن","Sombre","গাঢ়","Escuro","Тёмная","Gelap"}},
        {"themebadlib",new[]{"Designsammlung konnte nicht gelesen werden. Die Datei blieb unverändert.","Could not load the theme collection. Its file was left unchanged.","无法读取主题集合。文件未被更改。","थीम संग्रह लोड नहीं हुआ। फ़ाइल में बदलाव नहीं किया गया।","No se pudo cargar la colección de temas. El archivo no se modificó.","تعذر تحميل مجموعة المظاهر. لم يتغير الملف.","Impossible de charger la collection de thèmes. Le fichier est resté intact.","থিম সংগ্রহ লোড হয়নি। ফাইল অপরিবর্তিত আছে।","Não foi possível carregar a coleção de temas. O arquivo não foi alterado.","Не удалось загрузить коллекцию тем. Файл не изменён.","Kumpulan tema tidak dapat dimuat. Berkasnya tidak diubah."}},
        {"themesaveerr",new[]{"Design konnte nicht gespeichert werden.","Could not save the theme.","无法保存主题。","थीम सहेजी नहीं जा सकी।","No se pudo guardar el tema.","تعذر حفظ المظهر.","Impossible d’enregistrer le thème.","থিম সংরক্ষণ করা যায়নি।","Não foi possível salvar o tema.","Не удалось сохранить тему.","Tema tidak dapat disimpan."}},
        {"themelimit",new[]{"Maximal 20 importierte Designs sind möglich.","Up to 20 imported themes are allowed.","最多可以导入 20 个主题。","अधिकतम 20 थीम आयात की जा सकती हैं।","Se permiten hasta 20 temas importados.","يمكن استيراد ٢٠ مظهرًا كحد أقصى.","Vous pouvez importer jusqu’à 20 thèmes.","সর্বোচ্চ ২০টি থিম আমদানি করা যায়।","É possível importar até 20 temas.","Можно импортировать не более 20 тем.","Maksimal 20 tema dapat diimpor."}},
        {"themeinvalid",new[]{"Ungültige Theme-Datei. Das bisherige Design bleibt aktiv.","Invalid theme file. The previous theme stays active.","主题文件无效。原主题仍保持启用。","थीम फ़ाइल अमान्य है। पिछली थीम सक्रिय रहेगी।","Archivo de tema no válido. Se mantiene el tema anterior.","ملف المظهر غير صالح. يبقى المظهر السابق نشطًا.","Fichier de thème non valide. Le thème précédent reste actif.","থিম ফাইলটি অবৈধ। আগের থিম সক্রিয় থাকবে।","Arquivo de tema inválido. O tema anterior continua ativo.","Некорректный файл темы. Предыдущая тема остаётся активной.","Berkas tema tidak valid. Tema sebelumnya tetap aktif."}},
        {"language",new[]{"Sprache","Language","语言","भाषा","Idioma","اللغة","Langue","ভাষা","Idioma","Язык","Bahasa"}},
        {"existing",new[]{"Bitte zuerst den anderen Headset-Wachhalter schließen.","Close the other Headset-Wachhalter window first.","请先关闭另一个 Headset-Wachhalter 窗口。","पहले दूसरी Headset-Wachhalter विंडो बंद करें।","Cierra primero la otra ventana de Headset-Wachhalter.","أغلق نافذة Headset-Wachhalter الأخرى أولًا.","Fermez d’abord l’autre fenêtre de Headset-Wachhalter.","প্রথমে অন্য Headset-Wachhalter উইন্ডো বন্ধ করুন।","Feche primeiro a outra janela do Headset-Wachhalter.","Сначала закройте другое окно Headset-Wachhalter.","Tutup dahulu jendela Headset-Wachhalter yang lain."}},
        {"yes",new[]{"Ja","Yes","是","हाँ","Sí","نعم","Oui","হ্যাঁ","Sim","Да","Ya"}},
        {"no",new[]{"Nein","No","否","नहीं","No","لا","Non","না","Não","Нет","Tidak"}},
        {"ok",new[]{"OK","OK","确定","ठीक है","Aceptar","موافق","OK","ঠিক আছে","OK","ОК","OK"}},
        {"value",new[]{"Wiedergabegerät {0}","Playback device {0}","播放设备 {0}","प्लेबैक डिवाइस {0}","Dispositivo de reproducción {0}","جهاز التشغيل {0}","Périphérique de lecture {0}","প্লেব্যাক ডিভাইস {0}","Dispositivo de reprodução {0}","Устройство воспроизведения {0}","Perangkat pemutaran {0}"}},
    };
}
