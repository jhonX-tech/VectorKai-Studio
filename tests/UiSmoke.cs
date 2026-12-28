// Prueba de integración local: ventana fuera de pantalla y capturas del cliente.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using VectorKai.Ui;
using KaiEngire_for_vector;

internal static class UiSmoke
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static T Field<T>(object o,string name) { return (T)o.GetType().GetField(name,Private).GetValue(o); }
    static void Run(object o,string name,params object[] args) { o.GetType().GetMethod(name,Private).Invoke(o,args); }
    static void Check(bool pass,string msg) { if(!pass) throw new Exception(msg); }
    static string qa = AppDomain.CurrentDomain.BaseDirectory;
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
    static void Large(Form s) {
        // Un hijo admite capturas grandes también en pantallas de 720p.
        Check(SetWindowPos(s.Handle,IntPtr.Zero,0,0,1504,946,0x14) && s.ClientSize==new Size(1504,946)
              && s.Size==s.ClientSize,"Ventana de prueba");
    }
    static void Capture(Form f,string name) {
        Application.DoEvents(); f.Refresh();
        var panel=f is MainShell?Field<SectionStack>(f,"_vectorSettings"):null;
        if(panel!=null && panel.Visible)Check(!panel.HorizontalScroll.Visible,"Desplazamiento horizontal en "+name);
        if(name=="editor-compacto" || name=="automatico")
            Check(!panel.VerticalScroll.Visible,"Última sección recortada en "+name);
        using(var bmp = new Bitmap(f.Width,f.Height)) {
            f.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));
            bmp.Save(Path.Combine(qa,name+".png"));
        }
    }
    static RoundState Wait(VectorKaiController c) {
        DateTime limit = DateTime.UtcNow.AddSeconds(16);
        while(Field<RoundState>(c,"_ready")==null && DateTime.UtcNow<limit) { Application.DoEvents(); Thread.Sleep(10); }
        var state=Field<RoundState>(c,"_ready");
        Check(state!=null, c.Shell.Status.Text);
        Console.WriteLine(state.Summary);
        return state;
    }
    static void Drag(VectorCanvas canvas,Point start,int dx,int dy) {
        Run(canvas,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,start.X,start.Y,0));
        Run(canvas,"OnMouseMove",new MouseEventArgs(MouseButtons.Left,0,start.X+dx,start.Y+dy,0));
        Run(canvas,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,start.X+dx,start.Y+dy,0));
    }
    static Point ScreenPoint(VectorCanvas canvas,int index) {
        var frame=canvas.GetType().GetMethod("Frame",Private).Invoke(canvas,null);
        return Point.Round((PointF)canvas.GetType().GetMethod("Pixel",Private).Invoke(canvas,new object[]{index,frame}));
    }
    static void TestEditing(VectorKaiController c,VectorCanvas canvas,RoundState objects){
        var s=c.Shell;
        Large(s);s.ShowTab(1);
        var svg=canvas.Vector;
        var original=File.ReadAllText(objects.SvgPath);
        int circle=svg.Layers.FindIndex(l=>l.Id.StartsWith("Circulo-"));
        var layer=svg.Layers[circle];
        canvas.SelectLayer(layer);
        var old=svg.Geometry(circle);
        Drag(canvas,ScreenPoint(canvas,0),44,-19);
        var altered=svg.Geometry(circle);
        Check(svg.Edited && altered.Points[0]!=old.Points[0],"Arrastrar ancla");
        int end=altered.Points.Length-1;
        Check(altered.Points[end]==altered.Points[0] && altered.Points[end-1]!=old.Points[end-1],"Mover ambos extremos y tiradores del cierre");
        Drag(canvas,ScreenPoint(canvas,1),-9,28);
        Check(svg.Geometry(circle).Points[1]!=altered.Points[1] && svg.Geometry(circle).Points[0]==altered.Points[0],"Editar tirador de curva");
        Check(s.EditKey(Keys.Control|Keys.Z) && svg.Geometry(circle).Points[1]==altered.Points[1],"Deshacer tirador");
        s.EditKey(Keys.Control|Keys.Y);
        Check(svg.Geometry(circle).Points[1]!=altered.Points[1],"Rehacer tirador");
        string path=Path.Combine(qa,"editado.svg");
        string png=Path.Combine(qa,"editado.png");
        Check(svg.Recolor(layer,new[]{Theme.Gold,Theme.Red}),"Cambiar paradas");
        canvas.FinishEdit();
        Check(svg.Recolor(svg.Layers[0],new[]{Color.FromArgb(255,244,223)}),"Cambiar color del fondo");
        canvas.FinishEdit();
        Capture(s,"nodos");
        Run(c,"SaveResult",objects,path,false);
        Run(c,"SaveResult",objects,png,true);
        var xml=File.ReadAllText(path);
        Check(xml.Contains("stop-color=\"#FFC143\"") && xml.Contains("fill=\"#FFF4DF\"") &&
            !xml.Contains("<circle ") && xml.Contains("<polygon ") && xml.Contains("id=\"obj-006\""),"Exportar geometría y rellenos");
        using(var restored=SvgPreview.Read(path,()=>false)){
            Check(restored.Layers[circle].First.ToArgb()==Theme.Gold.ToArgb() && restored.Geometry(circle).Points.Length==old.Points.Length,"Releer SVG editado");
            Check(Math.Abs(restored.Geometry(circle).Points[0].X-altered.Points[0].X)<.001,"Coordenadas de nodo");
        }
        using(var readback=new Bitmap(png))Check(readback.GetPixel(5,5).B==223 && readback.GetPixel(310,490).R>230,"PNG editado");
        s.Layers.Toggle(18);
        var hidden=svg.VisibleSvg(objects.SvgPath);
        Check(!hidden.Contains("Fondo-001") && hidden.Contains("#FFC143"),"Edición con grupos ocultos");
        s.Layers.ShowAll();
        Run(c,"Start",objects,false);
        Check(Wait(c)==objects && canvas.Vector.VisibleSvg(objects.SvgPath)==xml,"Volver a una versión editada");
        svg=canvas.Vector;
        for(int i=0;i<4;i++)canvas.Undo(false);
        Check(svg.VisibleSvg(objects.SvgPath)==original && !svg.Edited,"Deshacer hasta recuperar SVG exacto");
        canvas.Undo(true);
        svg.Recolor(svg.Layers[1],new[]{Color.Red,Color.Red});
        var shadow=svg.VisibleSvg(objects.SvgPath);
        Check(shadow.Contains("stop-color=\"#FF0000\" stop-opacity=\"0.0000\"") && !svg.History.CanRedo,"Conservar opacidad y descartar rama");
        canvas.Undo(false);canvas.Undo(false);
        // Editar un trazado compuesto sin perder las contraformas de la letra.
        int eight=svg.Layers.FindLastIndex(l=>l.Id.StartsWith("Contorno-"));
        for(int n=0;n<svg.Count;n++){
            var d=svg.Geometry(n);
            if(Array.FindAll(d.Types,b=>(b&7)==0).Length>=3){eight=n;break;}
        }
        canvas.SelectLayer(svg.Layers[eight]);
        Drag(canvas,ScreenPoint(canvas,0),2,0);
        var changedPath=svg.VisibleSvg(objects.SvgPath);
        Check(svg.Edited && changedPath.Contains("fill-rule=\"evenodd\""),"Contorno editado con huecos");
        File.WriteAllText(Path.Combine(qa,"letra.svg"),changedPath);
        using(var again=SvgPreview.Read(Path.Combine(qa,"letra.svg"),()=>false))
            Check(Array.FindAll(again.Geometry(eight).Types,b=>(b&7)==0).Length>=3,"Los huecos se conservan al volver a abrir");
        canvas.Undo(false);canvas.Tool(0);
        Check(s.HasPendingEdits(),"Cambio sin guardar tras deshacer");
        Run(c,"SaveResult",objects,Path.Combine(qa,"restablecido.svg"),false);
        Check(!s.HasPendingEdits(),"Guardar después de deshacer");
        s.ShowTab(0);s.ClientSize=new Size(1260,690);
    }
    static void TestRamps(VectorKaiController c, VectorCanvas canvas){
        var s=c.Shell;
        string input=Path.Combine(qa,"Degradados.png");
        using(var b=new Bitmap(720,272)){
            using(var g=Graphics.FromImage(b))g.Clear(Color.White);
            for(int i=0;i<3;i++){
                for(int y=0;y<200;y++)for(int x=0;x<200;x++){
                    double dx=(x+.5-60)/100.0,dy=(y+.5-130)/100.0;
                    double t=i==0?(2*x+y+1.5)/600:Math.Min(1.0,Math.Sqrt(dx*dx+dy*dy));
                    double a=Math.Max(0,1-t/.4),d=Math.Max(0,(t-.4)/.6);
                    Color color=i==1 ? Color.FromArgb((int)Math.Round(230-178*t),48,(int)Math.Round(32+162*t)) :
                        Color.FromArgb((int)Math.Round(252+3*a-153*d),(int)Math.Round(69+136*a-48*d),(int)Math.Round(37+49*a+37*d));
                    b.SetPixel(30+i*230+x,36+y,color);
                }
            }
            b.Save(input,System.Drawing.Imaging.ImageFormat.Png);
        }
        Run(c,"LoadInputImage",input);
        var r=Wait(c);
        var svg=canvas.Vector;
        Check(svg.Layers.Count==4 && svg.Layers[1].Colors.Length==3 && svg.Layers[2].Radial &&
            svg.Layers[3].Radial && svg.Layers[3].Colors.Length==3,"Tres tipos de degradado");
        File.Copy(r.SvgPath,Path.Combine(qa,"Degradados.svg"),true);
        s.ShowTab(1);
        Capture(s,"rampas");
        string png=Path.Combine(qa,"Degradados-render.png");
        svg.ExportPng(png);
        using(var raster=new Bitmap(png)) {
            float scale=raster.Width/720f;
            var second=raster.GetPixel((int)(320*scale),(int)(166*scale));
            var third=raster.GetPixel((int)(590*scale),(int)(166*scale));
            var middle=raster.GetPixel((int)(110*scale),(int)(116*scale));
            Check(second.R>210 && third.R>242 && Math.Abs(third.G-69)<12 && middle.R>242 && Math.Abs(middle.G-69)<12,"Posición y mezcla de las paradas en PNG");
        }
        var layer=svg.Layers[1];
        using(var dialog=new ColorEditor(layer)){
            dialog.StartPosition=FormStartPosition.Manual;dialog.ShowInTaskbar=false;dialog.Location=new Point(-6000,-6000);
            dialog.Show();
            var box=Field<TextBox>(dialog,"_hex");
            var tabs=Field<SegmentedControl>(dialog,"_tabs");
            tabs.SelectedIndex=1;
            box.Text="#X1";
            Check(!Field<FlatButton>(dialog,"_apply").Enabled,"Rechazar HEX incompleto");
            box.Text="#FD771B";
            Capture(dialog,"selector");
            Check(svg.Recolor(layer,dialog.Values),"Recolorear la parada central");
            dialog.Close();
        }
        canvas.FinishEdit();
        string changed=svg.VisibleSvg(r.SvgPath);
        Check(changed.Contains("#FD771B") && changed.Contains("offset=\"0.4000\""),"Posición editable");
        canvas.Undo(false);
        Check(!svg.Edited && svg.VisibleSvg(r.SvgPath)==File.ReadAllText(r.SvgPath),"Deshacer degradado");
    }
    static void TestTools(VectorKaiController c,VectorCanvas canvas){
        var s=c.Shell;
        var r=Field<RoundState>(c,"_ready");
        var svg=canvas.Vector;
        string original=svg.VisibleSvg(r.SvgPath);
        canvas.Tool(5);
        var frame=(RectangleF)canvas.GetType().GetMethod("Frame",Private).Invoke(canvas,null);
        Point body=Point.Round(new PointF(frame.X+frame.Width*128/720,frame.Y+frame.Height/2));
        Drag(canvas,body,14,-7);
        Check(svg.TransformOf(1)!=null && s.HasPendingEdits(),"Movimiento de figura");
        var p=svg.Geometry(1).Points[0];
        Check(s.EditKey(Keys.Shift|Keys.Right) && Math.Abs(svg.Geometry(1).Points[0].X-p.X-10)<.01,"Flecha con Mayús");
        canvas.Undo(false);
        canvas.TransformSelection(1,0,0);
        Check(Math.Abs(svg.Geometry(1).Points[0].X-p.X-200)<.01,"Reflejo horizontal");
        canvas.TransformSelection(2,0,0);
        Check(Math.Abs(svg.Geometry(1).Points[0].Y-p.Y-200)<.01,"Reflejo vertical");
        canvas.TransformSelection(3,0,0);
        Check(Math.Abs(svg.Geometry(1).Points[0].Y-p.Y)<.01,"Giro izquierdo");
        canvas.TransformSelection(4,0,0);
        Check(Math.Abs(svg.Geometry(1).Points[0].Y-p.Y-200)<.01,"Giro derecho");
        Check(svg.VisibleSvg(r.SvgPath).Contains("transform=\"matrix(") && svg.VisibleSvg(r.SvgPath).Contains("<rect x=\"30\""),"Conservar primitiva");
        var old=svg.Geometry(1).Points[0];
        Drag(canvas,ScreenPoint(canvas,0),-12,-6);
        var after=svg.Geometry(1).Points[0];
        Check(after.X<old.X-4,"Mover nodo tras transformar");
        string transformed=svg.VisibleSvg(r.SvgPath);
        var path=Path.Combine(qa,"transformado.svg");
        Run(c,"SaveResult",r,path,false);
        Check(!s.HasPendingEdits(),"Edición guardada");
        using(var restored=SvgPreview.Read(path,()=>false)){
            var again=restored.Geometry(1).Points[0];
            Check(Math.Abs(again.X-after.X)<.01 && Math.Abs(again.Y-after.Y)<.01,"Relectura de matriz y nodos");
            restored.ExportPng(Path.Combine(qa,"leido.png"));
        }
        svg.ExportPng(Path.Combine(qa,"transformado.png"));
        using(var b=new Bitmap(Path.Combine(qa,"transformado.png")))
        using(var b2=new Bitmap(Path.Combine(qa,"leido.png"))){
            Check(b.GetPixel(154,195).R<160 && b.GetPixel(154,195).ToArgb()==b2.GetPixel(154,195).ToArgb(),"Rotación y degradado en PNG");
        }
        canvas.SetZoom(1.1f);
        int before=svg.History.Position;
        for(int i=0;i<4;i++){
            s.ChangeLanguage(i);
            Check(s.MainMenuStrip.Items[0].Text==new[]{"Archivo","File","文件","ファイル"}[i],"Idiomas del menú");
            s.ShowTab(1);Capture(s,"herramientas-"+i);
            s.ShowTab(0);Capture(s,"editor-"+i);
            Check(Wait(c)==r && canvas.Vector==svg && svg.History.Position==before &&
                Math.Abs(canvas.Zoom-1.1f)<.001 && svg.VisibleSvg(r.SvgPath)==transformed,"Idioma sin cambiar versión ni zoom");
        }
        canvas.ResetZoom();
        for(int i=0;i<before;i++)canvas.Undo(false);
        Check(svg.VisibleSvg(r.SvgPath)==original && s.HasPendingEdits(),"Deshacer tras guardar también modifica el documento");
        Run(c,"SaveResult",r,path,false);
        s.ChangeLanguage(0);canvas.Tool(0);
        s.ShowHome(true);
        Capture(s,"recientes");
        s.ShowHome(false);
        int count=s.Welcome.Count;
        string input=Path.Combine(qa,"Degradados.png");
        var close=Field<ToolStripMenuItem>(s,"_closeImage");
        var head=Field<FlatButton>(c,"_file").Parent;
        FlatButton x=null;
        foreach(Control candidate in head.Controls)if(candidate.AccessibleName=="Quitar imagen")x=(FlatButton)candidate;
        Check(x!=null && x.Visible,"Botón de quitar imagen");
        Run(x,"OnClick",EventArgs.Empty);
        Check(s.Home && !close.Enabled && canvas.Vector==null && canvas.Original==null &&
            Field<RoundState>(c,"_ready")==null && s.Welcome.Count==count-1 && File.Exists(input),"Quitar imagen sin borrar el archivo");
        Run(c,"LoadInputImage",input);
        close.PerformClick();
        for(int i=0;i<35;i++){Application.DoEvents();Thread.Sleep(10);}
        Check(s.Home && canvas.Vector==null && Field<RoundState>(c,"_ready")==null,"Quitar durante el procesamiento");
        Run(c,"LoadInputImage",input);
        Check(Wait(c)!=null && !s.Home && close.Enabled,"Abrir después de quitar");
    }
    static void TestAi(VectorKaiController c,VectorCanvas canvas,string sample,int count){
        var r=Field<RoundState>(c,"_ready");
        var xml=canvas.Vector.VisibleSvg(r.SvgPath);
        string legacy=Path.Combine(qa,sample+"-AI7.ai");
        string modern=Path.Combine(qa,sample+".ai");
        Check(Field<ToolStripMenuItem>(c.Shell,"_aiItem").Enabled && c.Shell.AiButton.Visible &&
            c.Shell.AiButton.Enabled && c.Shell.AiButton.Right<Field<FlatButton>(c.Shell,"_save").Left,"Acceso AI habilitado");
        c.WriteAi(legacy,xml,true);
        VectorKaiController.VerifyAi(legacy,true);
        string data=File.ReadAllText(legacy);
        Check(data.Split(new[]{"%AI5_BeginLayer"},StringSplitOptions.None).Length==count+1 &&
            data.Contains(count==4?" L\n":" C\n") && data.Contains("%AI5_BeginGradient:"),"Capas y curvas AI 7");
        bool fakeAccepted=false;
        string fake=Path.Combine(qa,"generico.pdf");
        File.WriteAllText(fake,"%PDF-1.7\n"+new string(' ',130)+"\n%%EOF");
        try{VectorKaiController.VerifyAi(fake,false);fakeAccepted=true;}catch(InvalidDataException){}
        Check(!fakeAccepted,"No aceptar PDF sin datos específicos de Illustrator");
        if(count==19)Check(data.Contains("*u\n") && data.Contains("(Sol) Ln") && data.Contains("6 Bn"),"Huecos y nombres AI 7");
        string converter=Environment.GetEnvironmentVariable("VECTORKAI_TEST_CONVERTER");
        var cfg=Field<string>(c,"_aiConfig");
        if(!string.IsNullOrEmpty(converter)){
            c.SetAiConverter(converter);
            Check(c.ConverterPath()==converter,"Conversor reconocido");
            File.WriteAllLines(cfg,new[]{converter,"sin huella"});
            Check(c.ConverterPath()==null,"Si cambia el conversor debe volver a seleccionarse");
            c.SetAiConverter(converter);
            string warning=c.WriteAi(modern,xml,false);
            Check(warning.Length==0,warning);
            VectorKaiController.VerifyAi(modern,false);
            Console.WriteLine("AI compatible OK "+sample);
            File.Delete(cfg);
        }
        bool failed=false;
        try{c.WriteAi(legacy,xml,false);}catch(InvalidOperationException){failed=true;}
        Check(failed && File.ReadAllText(legacy)==data,"Conservar el AI previo cuando no hay conversor");
        failed=false;
        try{VectorKaiController.VerifyAi(r.SvgPath,false);}catch(InvalidDataException){failed=true;}
        Check(failed && canvas.Vector.VisibleSvg(r.SvgPath)==xml,"Rechazar SVG renombrado y conservar la sesión");
    }
    static void TestStudio(VectorKaiController c,VectorCanvas canvas){
        var s=c.Shell;Large(s);
        var first=Wait(c);var svg=canvas.Vector;
        Check(svg.Layers.Count==4,"Proyecto de prueba");
        string original=svg.FullSvg(first.SvgPath);
        string id=svg.Layers[1].Id;
        string[] ids={id};
        Check(svg.ChangeLayers("rename",ids,-1,"Luz & color")!=null && svg.Layers[1].Name=="Luz & color","Nombre y caracteres especiales");
        canvas.FinishEdit();
        c.LayerCommand("duplicate",ids,-1);
        string copy=svg.Layers[2].Id;
        Check(svg.Layers.Count==5 && copy!=id && svg.Layers[2].Gradient,"Duplicar capa con degradado");
        Check(svg.Recolor(svg.Layers[2],new[]{Theme.Gold,Theme.Accent,Theme.Red}),"Cambiar solo el degradado duplicado");
        canvas.FinishEdit();
        svg.Transform(2,0,14,-12);canvas.FinishEdit();
        svg.ChangeLayers("opacity",new[]{copy},-1,"55");canvas.FinishEdit();
        c.LayerCommand("move",new[]{copy},4);
        Check(svg.Layers[4].Id==copy && svg.Layers[4].Percent==55 && svg.Layers[1].First!=svg.Layers[4].First,"Mover con opacidad y pintura independiente");
        c.LayerCommand("lock",new[]{copy},-1);
        Check(svg.Layers[4].Locked && !svg.Visible(4) && svg.ChangeLayers("delete",new[]{copy},-1,"")==null,"Respetar bloqueo");
        string before=svg.FullSvg(first.SvgPath);int steps=svg.History.Position;
        for(int i=0;i<steps;i++)canvas.Undo(false);
        Check(svg.FullSvg(first.SvgPath)==original && !svg.Edited,"Deshacer estructura y geometría");
        for(int i=0;i<steps;i++)canvas.Undo(true);
        Check(svg.FullSvg(first.SvgPath)==before,"Rehacer estructura y geometría");
        s.Layers.Toggle(3);
        c.LayerCommand("delete",ids,-1);
        Check(svg.Hidden.Count==0 && svg.Layers.Count==4,"Eliminar capa oculta");
        canvas.Undo(false);
        Check(svg.Hidden.Contains(id) && svg.Layers.Count==5,"Recuperar visibilidad al deshacer");
        string[] merge={svg.Layers[2].Id,svg.Layers[3].Id};
        c.LayerCommand("merge",merge,-1);
        Check(svg.Layers.Count==4 && svg.Count==5 && svg.Layers[2].Mixed,"Combinar sin perder figuras");
        canvas.Undo(false);
        s.BackgroundSeg.SelectedIndex=1;
        var second=Wait(c);Run(c,"Record",second);
        Run(c,"Start",first,false);Wait(c);
        Check(canvas.Vector.FullSvg(first.SvgPath)==before,"Edición al cambiar de versión");
        s.Views.SelectedIndex=1;canvas.SetZoom(1.15f);
        var path=Path.Combine(qa,"Estudio.vkp");
        c.SaveProject(path);
        Check(File.Exists(path) && !s.HasPendingEdits(),"Guardar proyecto");
        c.SaveProject(path);
        Run(c,"CloseImage");
        Check(canvas.Vector==null && s.Home,"Cerrar proyecto");
        c.OpenProject(path);
        var saved=Wait(c);svg=canvas.Vector;
        Check(s.Versions().Count==2 && saved==s.Versions()[0] && saved.Hidden.Contains(id) && saved.Background==0 &&
            !s.HasPendingEdits() && Math.Abs(canvas.Zoom-1.15)<.01 && canvas.Mode==1,"Reabrir versión activa, capas y vista");
        Check(svg.FullSvg(saved.SvgPath)==before && !svg.VisibleSvg(saved.SvgPath).Contains("Luz &amp; color"+(char)34),"Exportar solo visibles");
        Check(File.Exists(Field<string>(c,"_currentInputPath")) && canvas.Original.Width==720,"Imagen integrada");
        s.ShowTab(1);Capture(s,"studio");
        TestAi(c,canvas,"Capas visibles",4);
        var bad=Path.Combine(qa,"incorrecto.vkp");File.WriteAllText(bad,"incorrecto");
        bool failed=false;
        try{c.OpenProject(bad);}catch(InvalidDataException){failed=true;}
        Check(failed && canvas.Vector==svg && Wait(c)==saved,"Abrir proyecto inválido conserva documento");
        s.Layers.ShowAll();
        Check(s.HasPendingEdits(),"Visibilidad pendiente de guardar");
        s.Layers.Toggle(3);
        var other=s.Versions()[1];
        Run(c,"Start",other,false);Check(Wait(c)==other && other.Background==1,"Segunda versión restaurada");
        s.BackgroundSeg.SelectedIndex=0;Check(Wait(c)!=null && canvas.Vector.Layers.Count==4,"Vectorizar de nuevo la imagen incorporada");
        Run(c,"Start",saved,false);Wait(c);
        int removed;
        string test="M0 0C0 5 2.5 7.5 5 7.5C7.5 7.5 10 5 10 0L10 20L5 20L0 20ZM2 10L3 10L3 12L2 12Z";
        string reduced=SvgPreview.ReducePath(test,.01f,out removed);
        Check(removed==2 && reduced=="M0 0C0 10 10 10 10 0L10 20L0 20ZM2 10L3 10L3 12L2 12Z","Simplificar curvas y líneas respetando huecos");
        // El guardado debe incluir el diseño vectorizado y cada variante aunque se borre la copia de entrada.
        s.Views.SelectedIndex=2;canvas.ResetZoom();
        string testImage=Path.Combine(qa,"studio-original.png");
        File.Copy(Path.GetFullPath(Path.Combine(qa,@"..\..\pruebas\Diseno.png")),testImage,true);
        Run(c,"LoadInputImage",testImage);
        var design=Wait(c);svg=canvas.Vector;
        Check(svg.Layers.Count==19,"Objetos nativos en el ejemplo");
        int circle=svg.Layers.FindIndex(l=>l.Id.StartsWith("Circulo-"));
        string circleId=svg.Layers[circle].Id;
        canvas.SelectLayer(svg.Layers[circle]);Drag(canvas,ScreenPoint(canvas,0),14,0);canvas.Tool(0);
        string nodes=svg.FullSvg(design.SvgPath);
        s.BackgroundSeg.SelectedIndex=1;
        var variant=Wait(c);
        s.BackgroundSeg.SelectedIndex=0;
        variant=Wait(c);svg=canvas.Vector;
        int n=svg.Layers.FindIndex(l=>l.Id==circleId);
        Check(svg.Recolor(svg.Layers[n],new[]{Theme.Gold,Theme.Red}),"Color de la marca");
        canvas.FinishEdit();
        svg.ChangeLayers("rename",new[]{circleId},-1,"Sol");canvas.FinishEdit();
        int k=svg.Layers.FindIndex(l=>l.Id.StartsWith("Hexagono-"));
        string hex=svg.Layers[k].Id;
        svg.ChangeLayers("rename",new[]{hex},-1,"Hexágono");canvas.FinishEdit();
        c.LayerCommand("lock",new[]{hex},-1);
        var baseline=svg.FullSvg(variant.SvgPath);
        string removedText=svg.ChangeLayers("all",new string[0],-1,"0.25");
        Console.WriteLine("Studio · Nodos eliminados en diseño "+removedText);
        Check(int.Parse(removedText)>0,"Optimización real");
        canvas.FinishEdit();
        canvas.Undo(false);
        Check(svg.FullSvg(variant.SvgPath)==baseline,"Restauración exacta tras optimizar");
        canvas.Undo(true);
        string after=svg.FullSvg(variant.SvgPath);
        Check(after.Contains("<polygon ") && after.Contains("<circle ") && after.Contains("Sol"),"Conservar primitivas y nombres");
        string example=Path.Combine(qa,"Diseno.vkp");
        c.SaveProject(example);
        Run(c,"CloseImage");File.Delete(testImage);
        c.OpenProject(example);
        var active=Wait(c);
        Check(s.Versions().Count==2 && canvas.Vector.FullSvg(active.SvgPath)==after,"Proyecto sin PNG de origen");
        s.ShowTab(1);s.Layers.FocusLayer(circleId);Capture(s,"studio-diseno");
        TestAi(c,canvas,"Diseño",19);
        using(var screen=new Bitmap(Path.Combine(qa,"studio-diseno.png")))
            Check(screen.GetPixel(877,646).G<110,"El extremo del degradado vertical no se repite");
        for(int language=1;language<4;language++){
            s.ChangeLanguage(language);
            Check(Field<ToolStripMenuItem>(s,"_aiItem").Text==Idioma.T("Exportar a Illustrator (.ai)…") && Field<ToolStripMenuItem>(s,"_saveProject").Text==Idioma.T("Guardar proyecto…"),"Menú de proyecto localizado");
            Check(canvas.Vector.Layers[n].Name=="Sol","Preservar los nombres personalizados en cualquier idioma");
        }
        s.ChangeLanguage(0);
        Control rows=Field<Control>(s.Layers,"_items");
        int top=canvas.Vector.Layers.Count-1;
        s.Layers.FocusLayer(canvas.Vector.Layers[top].Id);
        string moving=canvas.Vector.Layers[top-1].Id;
        Run(rows,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,105,85,0));
        Run(rows,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,105,28,0));
        Check(canvas.Vector.Layers[top].Id==moving,"Arrastrar fila de capa");
        canvas.Undo(false);
        Check(!s.HasPendingEdits(),"Deshacer el cambio de orden");
        Run(c,"Start",s.Versions()[0],false);
        Check(Wait(c)!=active && canvas.Vector.FullSvg(s.Versions()[0].SvgPath)==nodes,"Recuperar nodos de versión inactiva");
        string blocked=Path.Combine(qa,"alterado.vkp");
        File.Copy(example,blocked,true);
        using(var fs=File.Open(blocked,FileMode.Open,FileAccess.ReadWrite))
        using(var zip=new System.IO.Compression.ZipArchive(fs,System.IO.Compression.ZipArchiveMode.Update)){
            using(var output=new StreamWriter(zip.GetEntry("versions/1.svg").Open()))output.Write(after.Replace("</svg>","<script/></svg>"));
        }
        failed=false;
        try{c.OpenProject(blocked);}catch(InvalidDataException){failed=true;}
        Check(failed && Wait(c)==s.Versions()[0],"Rechazar un SVG ajeno al formato sin cambiar de documento");
        Run(c,"LoadInputImage",Path.Combine(qa,"marca.png"));
        var classic=Wait(c);s.OutputSeg.SelectedIndex=0;classic=Wait(c);
        string simple=Path.Combine(qa,"Clasico.vkp");c.SaveProject(simple);c.OpenProject(simple);
        Check(Wait(c).Editable==false && canvas.Vector.Count>0 && classic!=Wait(c),"Guardar y restaurar el trazado clásico");
        Console.WriteLine("Studio OK");
    }
    static Point Map(VectorCanvas canvas,float x,float y){
        var frame=(RectangleF)canvas.GetType().GetMethod("Frame",Private).Invoke(canvas,null);
        return Point.Round(new PointF(frame.Left+x*frame.Width/canvas.Vector.Width,frame.Top+y*frame.Height/canvas.Vector.Height));
    }
    static void ClickPoint(VectorCanvas canvas,Point p,int clicks=1){
        Run(canvas,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,clicks,p.X,p.Y,0));
        Run(canvas,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,clicks,p.X,p.Y,0));
    }
    static void TestProduction(VectorKaiController c,SvgPreview svg){
        int oldMode=c.Shell.Views.SelectedIndex;
        c.Shell.Views.SelectedIndex=1;
        var view=Field<VectorCanvas>(c,"_canvas");
        Check(view.AdjustComparison(Keys.Alt|Keys.Right) && Field<float>(view,"_split")>.5f,"Mover comparación");
        Check(view.AdjustComparison(Keys.Alt|Keys.Home) && Field<float>(view,"_split")==.5f,"Centrar comparación");
        c.Shell.Views.SelectedIndex=oldMode;
        var plan=svg.Plan(.15f);
        Check(plan.Lines.Count>=8 && plan.Open>0,"DXF pluma abierta");
        string inkFile=Path.Combine(qa,"tintas.zip");
        VectorKaiController.PublishExport(inkFile,".zip",p=>svg.InkExport(p));
        using(var z=System.IO.Compression.ZipFile.OpenRead(inkFile)){
            Check(z.Entries.Count==svg.Inks().Count && z.Entries.Count>1,"Color PNG");
            foreach(var entry in z.Entries)using(var stream=entry.Open())using(var img=Image.FromStream(stream))
                Check(img.Width==svg.Width && img.Height==svg.Height,"Dimensiones de tinta");
        }
        plan.Write(Path.Combine(qa,"arte.dxf"),200,false,false,0);
        var sample=new CutPlan{Width=100,Height=100};
        var pts=new[]{new PointF(0,0),new PointF(100,0),new PointF(100,100),new PointF(0,100)};
        sample.Add(0,pts,true);Array.Reverse(pts);sample.Add(1,pts,true);
        sample.Add(2,new[]{new PointF(0,0),new PointF(1,1),new PointF(0,.09f)},false);
        Check(sample.Duplicates==1 && sample.Open==1,"DXF repetición");
        sample.Write(Path.Combine(qa,"prueba.dxf"),200,true,true,.2);
        string backup=c.Backup(false);
        Check(backup!=null && File.Exists(backup) && c.Backup(false)==null && c.Shell.HasPendingEdits(),"Recuperación independiente");
        using(var project=ProjectFile.Read(backup,qa)){
            Check(project.Vector.Count==svg.Count,"Restaurar copia VKP");
        }
        File.Delete(backup);
        Directory.Delete(c.RecoveryFolder);
        Directory.Delete(c.StudioDir);
        string profile=Path.Combine(qa,"test-perfil.xml");
        c.SaveProfile(profile);
        var settings=ProjectFile.Parse(System.Xml.Linq.XElement.Load(profile));
        Check(settings.Editable==new RoundState(c.Shell).Editable,"Perfil guardado");
        var work=Directory.CreateDirectory(Path.Combine(qa,Guid.NewGuid().ToString("N"))).FullName;
        string input=Path.Combine(qa,"Degradados.png");
        c.BatchOne(input,work,settings);
        bool blocked=false;
        try{c.BatchOne(input,work,settings);}catch(IOException){blocked=true;}
        Check(blocked && File.Exists(Path.Combine(work,"Degradados.svg")),"Lote conserva archivo");
        using(var tool=new ProductionWindow(c)){
            tool.StartPosition=FormStartPosition.Manual;tool.Location=new Point(-5000,-5000);tool.ShowInTaskbar=false;
            tool.Show();
            for(int i=0;i<5;i++){tool.Page(i);Capture(tool,"produccion"+i);}
            for(int language=1;language<4;language++){
                c.Shell.ChangeLanguage(language);
                for(int tab=0;tab<5;tab++)tool.Page(tab);
            }
            c.Shell.ChangeLanguage(0);
            tool.Close();
        }
        Console.WriteLine("Producción OK");
    }
    static void TestPen(VectorKaiController c,VectorCanvas canvas){
        var s=c.Shell;Large(s);s.RecognizeItem.Checked=false;
        Run(c,"LoadInputImage",Path.GetFullPath(Path.Combine(qa,@"..\..\pruebas\Geometria.png")));
        var round=Wait(c);var svg=canvas.Vector;
        var original=svg.FullSvg(round.SvgPath);
        s.ShowTab(1);canvas.ResetZoom();
        // Dividir una curva real y comprobar que no se altera su silueta ni el degradado.
        var circle=svg.Layers.Find(l=>l.Id.StartsWith("Circulo-Degradado"));
        canvas.SelectLayer(circle);
        int ci=svg.FirstShape(circle);var d=PenContour.Read(svg.Geometry(ci))[0];
        int nodes=d.Knots.Count;
        var expected=d.Evaluate(0,.5f);
        ClickPoint(canvas,Map(canvas,expected.X,expected.Y),2);
        var split=PenContour.Read(svg.Geometry(ci))[0];
        Check(split.Knots.Count==nodes+1,"Añadir nodo a una curva desde el lienzo");
        for(int j=0;j<=20;j++){
            float t=j/20f;
            Check(PenContour.Square(split.Evaluate(t<.5f?0:1,t<.5f?2*t:2*t-1),d.Evaluate(0,t))<2,"Silueta del círculo");
        }
        Check(svg.FullSvg(round.SvgPath).Contains("url(#grad-"),"Conservar degradado");
        canvas.Undo(false);
        Check(svg.FullSvg(round.SvgPath)==original,"Deshacer división conserva la primitiva");
        var simple=new PenContour();
        simple.Knots.Add(new PenKnot(new PointF(4,3)){Out=new PointF(20,70)});
        simple.Knots.Add(new PenKnot(new PointF(160,40)){In=new PointF(38,140)});
        var old=new List<PointF>();
        for(int i=0;i<=100;i++)old.Add(simple.Evaluate(0,i/100f));
        simple.Split(0,.37f);
        for(int i=0;i<=100;i++)
            Check(PenContour.Square(old[i],simple.Evaluate(i<37?0:1,i<37?i/37f:(i-37)/63f))<.00001,"De Casteljau");
        Check(!simple.Closed && simple.Reshape(1,"delete") && !simple.Reshape(0,"delete"),"Proteger tramo mínimo");
        // Probar cancelación sin ensuciar el historial del documento.
        Check(s.EditKey(Keys.P),"Atajo P");
        ClickPoint(canvas,Map(canvas,120,200));
        Check(canvas.PenPending && s.EditKey(Keys.Escape) && !canvas.PenPending && !svg.Edited,"Cancelar pluma");
        var buttons=Field<FlatButton[]>(canvas,"_buttons");
        Run(buttons[9],"OnClick",EventArgs.Empty);
        var weight=Field<DarkSelect>(canvas,"_weight");
        weight.SelectedIndex=6;
        var a=Map(canvas,118,340);var b=Map(canvas,475,292);var z=Map(canvas,847,318);
        ClickPoint(canvas,a);
        Drag(canvas,b,128,57);
        ClickPoint(canvas,z);
        Check(s.EditKey(Keys.Control|Keys.Z) && Field<PenContour>(canvas,"_draft").Knots.Count==2,"Deshacer último punto");
        Check(s.EditKey(Keys.Control|Keys.Y) && Field<PenContour>(canvas,"_draft").Knots.Count==3,"Rehacer último punto");
        for(int i=3;i>=0;i--){
            s.ChangeLanguage(i);
            Check(s.Status.Text.Contains(new[]{"Pluma","Pen","钢笔","ペン"}[i]) && canvas.PenPending,"Idioma durante un trazo");
        }
        s.EditKey(Keys.P);
        Run(canvas,"OnMouseMove",new MouseEventArgs(MouseButtons.None,0,z.X+60,z.Y-60,0));
        Capture(s,"pluma");
        Check(!canvas.PenReady(),"No exportar un borrador");
        Run(buttons[0],"OnClick",EventArgs.Empty);
        Check(canvas.PenPending,"Cambiar de herramienta no descarta el trazo");
        Check(s.EditKey(Keys.Enter) && !canvas.PenPending && svg.Layers.Count==8,"Terminar trazo");
        TestProduction(c,svg);
        var path=svg.FullSvg(round.SvgPath);
        Check(path.Contains("fill=\"none\"") && path.Contains("stroke-width=\"8\""),"Trazo sin relleno y con grosor");
        canvas.Undo(false);
        Check(svg.FullSvg(round.SvgPath)==original && svg.Layers.Count==7,"Deshacer capa de pluma");
        canvas.Undo(true);
        Check(svg.FullSvg(round.SvgPath)==path,"Rehacer capa de pluma");
        var ink=svg.Layers[7];int index=svg.FirstShape(ink);
        canvas.SelectLayer(ink);
        using(var menu=(ContextMenuStrip)canvas.GetType().GetMethod("NodeMenu",Private).Invoke(canvas,new object[]{b})){
            var sizes=(ToolStripMenuItem)menu.Items[menu.Items.Count-1];
            Check(sizes.DropDownItems.Count==13,"Grosor desde clic derecho");
            ((ToolStripMenuItem)sizes.DropDownItems[8]).PerformClick();
        }
        Check(svg.PenWidth(index)==16 && svg.FullSvg(round.SvgPath).Contains("stroke-width=\"16\""),"Modificar grosor del trazo");
        canvas.Undo(false);
        Check(svg.PenWidth(index)==8 && svg.FullSvg(round.SvgPath)==path,"Deshacer grosor");
        ink.Locked=true;
        Check(!svg.SetPenWidth(index,12),"Respetar bloqueo");
        ink.Locked=false;
        Check(PenContour.Read(svg.Geometry(index))[0].Knots[1].In!=null,"Arrastrar genera curva");
        Check(svg.Recolor(ink,new[]{Color.MediumVioletRed}),"Color de trazo");
        path=svg.FullSvg(round.SvgPath);
        Check(path.Contains("fill=\"none\"") && path.Contains("stroke=\"#C71585\""),"Color solo en el trazo");
        for(int i=0;i<7;i++)svg.Hidden.Add(svg.Layers[i].Id);
        string test=Path.Combine(qa,"pluma-abierta.png");svg.ExportPng(test,1);
        using(var bmp=new Bitmap(test)){
            Check(bmp.GetPixel(475,292).A>180 && bmp.GetPixel(475,316).A==0,"Sin relleno en PNG");
        }
        Check(svg.Hit(new PointF(475,316),2)<0 && svg.Hit(new PointF(475,292),2)==index,"Seleccionar solo la línea");
        svg.Hidden.Clear();
        var ai=Path.Combine(qa,"Pluma-AI7.ai");
        svg.WriteClassicAi(ai);Check(File.ReadAllText(ai).Contains("\nS\n"),"AI7 sin relleno");
        string converter=Environment.GetEnvironmentVariable("VECTORKAI_TEST_CONVERTER");
        if(!string.IsNullOrEmpty(converter)){
            c.SetAiConverter(converter);
            string warning=c.WriteAi(Path.Combine(qa,"Pluma.ai"),svg.FullSvg(round.SvgPath),false);
            Check(warning.Length==0,warning);File.Delete(Field<string>(c,"_aiConfig"));
        }
        // Cerrar tocando el origen, editar esquinas y conservar la geometría tras mover.
        s.EditKey(Keys.P);
        var v=Map(canvas,325,304);var w=Map(canvas,500,260);
        ClickPoint(canvas,v);ClickPoint(canvas,w);ClickPoint(canvas,Map(canvas,618,307));ClickPoint(canvas,Map(canvas,489,344));ClickPoint(canvas,v);
        Check(!canvas.PenPending && svg.Layers.Count==9,"Cerrar y rellenar al pulsar el inicio");
        int shape=svg.FirstShape(svg.Layers[8]);var poly=PenContour.Read(svg.Geometry(shape))[0];
        Check(poly.Closed && poly.Knots.Count==4,"Cuatro esquinas");
        ClickPoint(canvas,w);
        Check(s.EditKey(Keys.S),"Atajo nodo suave");
        poly=PenContour.Read(svg.Geometry(shape))[0];
        Check(poly.Knots[1].In.HasValue && poly.Knots[1].Out.HasValue,"Nodo suave con dos tiradores");
        Check(s.EditKey(Keys.C),"Atajo esquina");
        Check(PenContour.Read(svg.Geometry(shape))[0].Knots[1].In==null,"Volver a esquina");
        Check(s.EditKey(Keys.Delete),"Atajo borrar nodo");
        Check(PenContour.Read(svg.Geometry(shape))[0].Knots.Count==3,"Eliminar nodo");
        canvas.Undo(false);
        Check(PenContour.Read(svg.Geometry(shape))[0].Knots.Count==4,"Restaurar nodo eliminado");
        canvas.TransformSelection(0,4,6);
        var segment=PenContour.Read(svg.Geometry(shape))[0].Evaluate(3,.5f);
        ClickPoint(canvas,Map(canvas,segment.X,segment.Y),2);
        Check(PenContour.Read(svg.Geometry(shape))[0].Knots.Count==5,"Insertar en cierre desplazado");
        string project=Path.Combine(qa,"Pluma.vkp");
        c.SaveProject(project);c.OpenProject(project);var reopened=Wait(c);
        svg=canvas.Vector;
        Check(svg.Layers.Count==9 && svg.FullSvg(reopened.SvgPath).Contains("fill=\"none\"") &&
            PenContour.Read(svg.Geometry(svg.FirstShape(svg.Layers[8])))[0].Knots.Count==5,"Abrir VKP con trazo y figura");
        Console.WriteLine("Pluma OK");
        int beforeAxis=c.Shell.Versions().Count;
        using(var snap=new Bitmap(c.OriginalLines)){
            string traced=c.TraceAxis(snap,170,false);
            c.UseAxis(traced);
            Check(c.Shell.Versions().Count==beforeAxis+1 && canvas.Vector.Count>0,"Versión de eje");
            string savedAxis=Path.Combine(qa,"Centro.vkp");
            c.SaveProject(savedAxis);c.OpenProject(savedAxis);
            var axis=Wait(c);
            Check(canvas.Vector.FullSvg(axis.SvgPath).Contains("fill=\"none\""),"Trazo de eje VKP");
            var cut=canvas.Vector.Plan(.15f);
            cut.Write(Path.Combine(qa,"Centro.dxf"),200,false,false,0);
            Capture(c.Shell,"centro");
            Console.WriteLine("Línea central OK");
        }
    }
    static void TestTypesetting(VectorKaiController c,VectorCanvas canvas){
        var s=c.Shell;Large(s);
        s.RecognizeItem.Checked=false;
        Run(c,"LoadInputImage",Path.GetFullPath(Path.Combine(qa,@"..\..\pruebas\Geometria.png")));
        var r=Wait(c);var svg=canvas.Vector;
        s.ShowTab(1);
        Check(s.Layers.EditLetters.Visible && !s.Layers.Review.Visible && !svg.Layers.Exists(l=>l.Transcript!=null),"Editor sin OCR");
        string original=svg.FullSvg(r.SvgPath);
        foreach(var i in new[]{1,2,3,0}){
            s.ChangeLanguage(i);
            using(var edit=new TextEditor(svg,null)){
                edit.StartPosition=FormStartPosition.Manual;edit.Location=new Point(-5800,-5200);
                edit.Show(s.Parent);
                Check(!edit.Apply.Enabled && edit.SelectedId==null,"Sin aplicar un texto vacío");
                edit.Input.Text=new[]{"Diseño & Kai","Design","设计工具","デザイン"}[i];
                edit.Bold.Checked=false;
                Check(edit.Apply.Enabled && edit.Text.StartsWith(Idioma.T("Editor de texto")),"Idioma del editor");
                Capture(edit,"texto-editor-"+i);edit.Close();
            }
        }
        // Usar el diálogo modal real y el botón T, además de probar la vía de teclado.
        bool visited=false;
        s.BeginInvoke((Action)delegate{
            var box=Application.OpenForms["TypeDialog"] as TextEditor;
            if(box==null)throw new Exception("Falta el editor modal");
            box.Input.Text="¡Diseño & <Kai>!";box.Families.SelectedItem="Arial";box.SizePx.Value=32;
            box.Bold.Checked=true;box.Ink=Color.FromArgb(190,34,81);
            visited=true;box.DialogResult=DialogResult.OK;
        });
        Run(Field<FlatButton[]>(canvas,"_buttons")[8],"OnClick",EventArgs.Empty);
        var title=svg.Layers.Find(l=>l.Transcript=="¡Diseño & <Kai>!");
        Check(visited && title!=null && title.Typeface=="Arial" && title.Heavy && title.Hex=="#BE2251","Crear texto e identificar estilo");
        string id=title.Id;
        Check(Math.Abs(svg.LetterBox(title).Height-32)<.2 && s.Layers.Review.Visible,"Altura del texto y acceso a revisión");
        string changed=svg.FullSvg(r.SvgPath);
        Check(changed.Contains("&amp; &lt;Kai&gt;") && !changed.Contains("<text "),"SVG en curvas con lectura escapada");
        canvas.Undo(false);Check(svg.FullSvg(r.SvgPath)==original,"Deshacer capa de texto");
        canvas.Undo(true);Check(svg.FullSvg(r.SvgPath)==changed,"Rehacer capa de texto");
        title=svg.Layers.Find(l=>l.Id==id);
        svg.Transform(svg.FirstShape(title),0,0,-4);canvas.FinishEdit();
        int count;
        string xml=svg.EditableText("Verdana",false,out count);
        Check(count==1 && xml.Contains("font-family=\"Arial\"") && xml.Contains("font-weight=\"bold\""),"Exportación editable con fuente propia");
        svg.Hidden.Add(id);Check(!svg.CanTypeset(title),"Texto oculto protegido");svg.Hidden.Remove(id);
        svg.ChangeLayers("lock",new[]{id},-1,"");Check(!svg.CanTypeset(svg.Layers.Find(l=>l.Id==id)),"Texto bloqueado protegido");
        canvas.Undo(false);
        string saved=Path.Combine(qa,"Tipos.vkp");
        c.SaveProject(saved);c.OpenProject(saved);Wait(c);
        svg=canvas.Vector;title=svg.Layers.Find(l=>l.Id==id);
        Check(title!=null && title.Heavy && svg.CanTypeset(title) && title.Transcript=="¡Diseño & <Kai>!","Reabrir capa de texto");
        s.Layers.FocusLayer(id);
        s.BeginInvoke((Action)delegate{
            var box=(TextEditor)Application.OpenForms["TypeDialog"];
            Check(box.SelectedId==id && box.Input.Text==title.Transcript,"Editar selección desde T");
            box.Input.Text="VectorKai";box.Bold.Checked=false;box.DialogResult=DialogResult.OK;
        });
        Check(s.EditKey(Keys.T) && svg.Layers.Find(l=>l.Id==id).Transcript=="VectorKai","Actualizar texto desde T");
        Check(svg.Layers.Count==8 && !svg.Layers.Find(l=>l.Id==id).Heavy,"Editar sin duplicar");
        Capture(s,"edicion-texto");
        Console.WriteLine("Editor de texto OK");
    }
    static void TestEngine(){
        var scene=new List<Primitive>();
        try{
            for(int k=0;k<10002;k++){
                var path=new GraphicsPath();
                if(k<10000)path.AddEllipse((k%100)*10,(k/100)*10,8,8);
                else path.AddRectangle(new Rectangle(432,455,50,50));
                var p=new Primitive{Path=path,Fill=k%2==0?Color.Coral:Color.Black,Stroke=.3f,Opacity=.65f};
                p.Measure();scene.Add(p);
            }
            var engine=new Renderer<Primitive>(scene,new SizeF(1000,1000));
            var dest=new RectangleF(-1760,-1840,4000,4000);
            using(var fast=new Bitmap(320,250))
            using(var full=new Bitmap(320,250)){
                foreach(bool outline in new[]{false,true}){
                    using(var g=Graphics.FromImage(fast)){g.Clear(Color.Transparent);engine.Draw(g,dest,i=>i!=4747,outline);}
                    Check(engine.LastCandidates<200,"El zoom debe descartar las figuras lejanas");
                    Console.WriteLine("Motor · "+engine.LastCandidates+" de "+scene.Count+" figuras candidatas");
                    using(var g=Graphics.FromImage(full)){g.Clear(Color.Transparent);engine.Draw(g,dest,i=>i!=4747,outline,false);}
                    for(int y=0;y<fast.Height;y++)for(int x=0;x<fast.Width;x++)
                        Check(fast.GetPixel(x,y)==full.GetPixel(x,y),"Píxel diferente al activar el índice");
                }
            }
            var at=new PointF(459,479);
            Check(engine.Hit(at,.5f,i=>true)==10001 && engine.Hit(at,.5f,i=>i!=10001)==10000,"Orden y visibilidad en selección");
            scene[10001].World=new float[]{1,0,0,1,-415,-435};
            scene[10001].Measure();engine.Refit(10001);
            Check(engine.Hit(at,.5f,i=>true)==10000 && engine.Hit(new PointF(44,44),.5f,i=>true)==10001,"Actualizar límites tras mover");
            Console.WriteLine("Motor gráfico OK");
        }finally{foreach(var p in scene)p.Path.Dispose();}
    }
    static void RecognitionSamples(){

 using(var page=new Bitmap(1000,600))using(var g=Graphics.FromImage(page)){
  g.SmoothingMode=SmoothingMode.AntiAlias;
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  g.Clear(Color.White);
  using(var title=new Font("Arial",72,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var body=new Font("Segoe UI",44,FontStyle.Regular,GraphicsUnit.Pixel)){
   g.DrawString("Diseño gráfico 2026",title,Brushes.MidnightBlue,65,50);
   g.DrawString("¡Hola, José!  123",body,Brushes.Black,65,210);
   g.DrawString("Promoción $25.50",body,Brushes.Black,65,310);
   g.DrawString("ÁÉÍÓÚ ñ 08",body,Brushes.DarkRed,65,410);
  }
  page.Save(Path.Combine(qa,"rotulo.png"),ImageFormat.Png);
 }
 using(var page=new Bitmap(560,640))using(var g=Graphics.FromImage(page)){
  g.SmoothingMode=SmoothingMode.AntiAlias;
  g.Clear(Color.White);
  g.FillEllipse(Brushes.SteelBlue,130,310,300,300);
  g.FillEllipse(Brushes.Orange,75,40,410,350);
  g.FillEllipse(Brushes.Black,173,174,46,57);
  g.FillEllipse(Brushes.Black,341,174,46,57);
  g.FillEllipse(Brushes.White,183,184,12,12);
  g.FillEllipse(Brushes.White,351,184,12,12);
  g.FillEllipse(Brushes.Firebrick,241,263,78,37);
  page.Save(Path.Combine(qa,"personaje.png"),ImageFormat.Png);
 }
    }
    static void TestRecognition(VectorKaiController c,VectorCanvas canvas){
        var s=c.Shell;Large(s);RecognitionSamples();
        s.RecognizeItem.Checked=true;
        if(!s.Automatic){s.ModeSeg.SelectedIndex=0;Wait(c);}
        if(s.OutputSeg.SelectedIndex!=1){s.OutputSeg.SelectedIndex=1;Wait(c);}
        foreach(string name in new[]{"personaje","personaje-local"}){
            string input=Path.Combine(qa,name+".png");
            if(!File.Exists(input))continue;
            s.RecognizeItem.Checked=false;
            Run(c,"LoadInputImage",input);Wait(c);
            using(var before=new Bitmap(canvas.Original.Width,canvas.Original.Height))
            using(var after=new Bitmap(before.Width,before.Height)){
                var frame=new RectangleF(0,0,before.Width,before.Height);
                using(var g=Graphics.FromImage(before))canvas.Vector.Draw(g,frame);
                s.RecognizeItem.Checked=true;Run(c,"LoadInputImage",input);var current=Wait(c);
                var figure=canvas.Vector;
                using(var g=Graphics.FromImage(after))figure.Draw(g,frame);
                for(int y=0;y<after.Height;y++)for(int x=0;x<after.Width;x++)
                    Check(after.GetPixel(x,y)==before.GetPixel(x,y),"El reconocimiento cambió la imagen");
                foreach(string label in new[]{"Ojo izquierdo","Ojo derecho","Boca","Rostro","Cuerpo"})
                    Check(figure.Layers.Exists(l=>l.Name==label),label);
                var eye=figure.Layers.Find(l=>l.Name=="Ojo izquierdo");
                figure.Hidden.Add(eye.Id);
                var filtered=figure.VisibleSvg(current.SvgPath);
                Check(!filtered.Contains("Ojo izquierdo") && filtered.Contains("Ojo derecho"),"Ojos independientes");
                figure.Hidden.Clear();
                s.ShowTab(1);s.Layers.FocusLayer(figure.Layers.Find(l=>l.Name=="Rostro").Id);Capture(s,name+"-capas");
                Console.WriteLine("Personaje OK "+name+" · "+figure.Layers.Count+" capas, 0 píxeles distintos");
                c.SaveProject(Path.Combine(qa,name+".vkp"));
            }
        }
        Run(c,"LoadInputImage",Path.Combine(qa,"marca.png"));Wait(c);
        Check(!canvas.Vector.Layers.Exists(l=>l.Name.StartsWith("Ojo ") || l.Transcript!=null),"Evitar falsos positivos en un símbolo");
        s.RecognizeItem.Checked=false;
        Run(c,"LoadInputImage",Path.GetFullPath(Path.Combine(qa,@"..\..\pruebas\Diseno.png")));
        Wait(c);
        var manual=canvas.Vector;
        var ids=manual.Layers.GetRange(7,12).ConvertAll(l=>l.Id).ToArray();
        Check(!manual.CanMarkText(new[]{manual.Layers[1].Id}),"Evitar convertir un degradado en texto");
        Check(manual.ChangeLayers("marktext",ids,-1,"VectorKai 08")!=null && manual.Layers.Count==8 &&
            manual.Layers[7].Transcript=="VectorKai 08","Marcar una frase manualmente");
        canvas.FinishEdit();canvas.Undo(false);
        Check(manual.Layers.Count==19,"Deshacer texto manual");
        s.RecognizeItem.Checked=true;
        Run(c,"LoadInputImage",Path.Combine(qa,"rotulo.png"));var round=Wait(c);
        if(round.Summary.Contains("OCR no disponible")){Console.WriteLine("Sin idioma de OCR local");return;}
        foreach(var item in canvas.Vector.Layers)if(item.Transcript!=null)Console.WriteLine("OCR · "+item.Transcript);
        Check(canvas.Vector.Layers.Exists(l=>l.Transcript=="Diseño gráfico 2026"),"OCR con ñ, tilde y números");
        s.ShowTab(1);Capture(s,"rotulo-capas");
        Run(c,"LoadInputImage",Path.GetFullPath(Path.Combine(qa,@"..\..\pruebas\Diseno.png")));
        round=Wait(c);var svg=canvas.Vector;
        var title=svg.Layers.Find(l=>l.Transcript=="VectorKai 08");
        Check(title!=null && svg.Layers.Count==8,"Agrupar los 12 contornos de la línea");
        string id=title.Id;
        s.ShowTab(1);Check(s.Layers.Review.Visible,"Revisar texto en Capas");Capture(s,"texto-capas");
        Check(svg.CanTypeset(title),"Editar una línea OCR recta");
        using(var dialog=new TextEditor(svg,id)){
            Check(dialog.SelectedId==id && dialog.Input.Text=="VectorKai 08","Editor con línea OCR");
        }
        string corrected=svg.Typeset(id,"Diseño & Kai","Arial",true,54,Color.Navy);
        canvas.FinishEdit();
        Check(corrected==id && svg.Layers.Count==8 && svg.Layers.Find(l=>l.Id==id).Transcript=="Diseño & Kai","Recomponer OCR en la misma capa");
        canvas.Undo(false);title=svg.Layers.Find(l=>l.Id==id);
        Check(title.Transcript=="VectorKai 08","Recuperar trazos de OCR");
        using(var box=new TextReview(svg,canvas.Original,delegate(string val){})){
            box.StartPosition=FormStartPosition.Manual;box.Location=new Point(-5400,-5300);box.Show(s.FindForm().Parent);
            Capture(box,"revisar");
            Check(box.Input.Text==title.Transcript,"Lectura en el cuadro");
            box.Input.Text="Diseño & <Kai> 09";
            Check(svg.CorrectText(box.Values),"Corrección");
            box.Close();
        }
        canvas.FinishEdit();
        Check(svg.FullSvg(round.SvgPath).Contains("&amp; &lt;Kai&gt;"),"Escapar caracteres de la corrección");
        canvas.Undo(false);Check(svg.Layers.Exists(l=>l.Transcript=="VectorKai 08"),"Deshacer OCR");
        canvas.Undo(true);Check(svg.Layers.Exists(l=>l.Transcript=="Diseño & <Kai> 09"),"Rehacer OCR");
        canvas.Undo(false);
        int count;
        svg.Hidden.Add(id);Check(!svg.EditableText("Arial",true,out count).Contains("<text") && count==0,"Respetar texto oculto");svg.Hidden.Clear();
        string xml=svg.EditableText("Arial",true,out count);
        Check(count==1 && xml.Contains("<text ") && xml.Contains("VectorKai 08</text>") && !svg.FullSvg(round.SvgPath).Contains("<text "),"Copia con texto y original en curvas");
        File.WriteAllText(Path.Combine(qa,"Texto.svg"),xml,new System.Text.UTF8Encoding(false));
        string converter=Environment.GetEnvironmentVariable("VECTORKAI_TEST_CONVERTER");
        if(!string.IsNullOrEmpty(converter)){
            c.SetAiConverter(converter);
            string warning=c.WriteAi(Path.Combine(qa,"Texto.ai"),xml,false);
            Check(warning.Length==0,warning);File.Delete(Field<string>(c,"_aiConfig"));
        }
        string png2=Path.Combine(qa,"Texto-2x.png");
        svg.Hidden.Add(svg.Layers[0].Id);svg.ExportPng(png2,2);svg.Hidden.Clear();
        using(var exported=new Bitmap(png2))Check(exported.Size==new Size(1920,1080) && exported.GetPixel(0,0).A==0,"PNG 2× transparente");
        // Las letras en arco solo se transcriben. Nunca se deben enderezar al exportar.
        var arcXml=svg.FullSvg(round.SvgPath).Replace("data-ocr=","data-art=\"1\" data-ocr=");
        string arcPath=Path.Combine(qa,"arco.svg");File.WriteAllText(arcPath,arcXml);
        using(var arc=SvgPreview.Read(arcPath,()=>false)){
            Check(!arc.EditableText("Arial",true,out count).Contains("<text ") && count==0,"Conservar letras artísticas");
        }
        string project=Path.Combine(qa,"Texto.vkp");c.SaveProject(project);c.OpenProject(project);Wait(c);
        Check(canvas.Vector.Layers.Exists(l=>l.Transcript=="VectorKai 08"),"OCR guardado en proyecto");
        Console.WriteLine("Reconocimiento OK");
    }
    [STAThread]
    static int Main() {
        try {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Control.CheckForIllegalCrossThreadCalls=true;
            string testFile=Path.Combine(qa,Guid.NewGuid().ToString("N")+".svg");
            try {
                VectorKaiController.PublishExport(testFile,".svg",p=>File.WriteAllText(p,"original"));
                try {
                    VectorKaiController.PublishExport(testFile,".svg",p=>{File.WriteAllText(p,"partial");throw new IOException();});
                }catch(IOException){}
                Check(File.ReadAllText(testFile)=="original","exportación interrumpida");
                try { VectorKaiController.PublishExport(testFile,".png",p=>File.WriteAllText(p,"png")); }
                catch(InvalidDataException){}
                Check(File.ReadAllText(testFile)=="original","extensión incorrecta");
                VectorKaiController.PublishExport(testFile,".svg",p=>File.WriteAllText(p,"final"));
                Check(File.ReadAllText(testFile)=="final","reemplazo completo");
            }finally{File.Delete(testFile);}
            string folder=Path.Combine(qa,"memoria-"+Guid.NewGuid().ToString("N"));
            var c=new VectorKaiController(null,folder);
            var s=c.Shell;
            s.StartPosition=FormStartPosition.Manual;
            // Un formulario hijo evita que la pantalla del equipo recorte las pruebas grandes.
            var host=new Form {ShowInTaskbar=false, StartPosition=FormStartPosition.Manual,
                Location=new Point(-6000,-6000), ClientSize=new Size(1200,625)};
            s.TopLevel=false;
            s.FormBorderStyle=FormBorderStyle.None;
            host.Controls.Add(s);
            s.Location=Point.Empty;
            host.Show(); s.Show();
            Large(s);
            string temp=Field<string>(c,"_sessionTempDir");
            Check(s.Home && s.Welcome.Visible,"Bienvenida");
            Capture(s,"inicio");
            var globe=Field<FlatButton>(s,"_language");
            var langMenu=Field<ContextMenuStrip>(s,"_languageMenu");
            var settings=Field<ToolStripMenuItem[]>(s,"_languages");
            foreach(int i in new[]{1,2,3,0,3,1,0}){
                Run(globe,"OnClick",EventArgs.Empty);
                Check(langMenu.Visible && !langMenu.IsDisposed,"Menú del globo disponible");
                langMenu.Items[i].PerformClick();Application.DoEvents();
                Check(!langMenu.Visible && !langMenu.IsDisposed && Idioma.Index==i && globe.Text==Idioma.Names[i],"Clic en idioma");
                Check(s.MainMenuStrip.Items[0].Text==Idioma.T("Archivo") && settings[i].Checked &&
                      ((ToolStripMenuItem)langMenu.Items[i]).Checked,"Traducción y marca de idioma");
                Idioma.Load(folder);Check(Idioma.Index==i,"Idioma persistente");
                if(i!=0)Capture(s,"inicio-"+i);
            }
            Run(globe,"OnClick",EventArgs.Empty);
            langMenu.Close();Application.DoEvents();
            Check(!langMenu.IsDisposed && Idioma.Index==0,"Cancelar sin cambiar el idioma");
            foreach(var i in new[]{3,2,1,0}){
                settings[i].PerformClick();Application.DoEvents();
                Check(Idioma.Index==i && ((ToolStripMenuItem)langMenu.Items[i]).Checked,"Idioma desde Ajustes");
                var help=(ToolStripMenuItem)s.MainMenuStrip.Items[2];
                string caption=new[]{"Licencias","Licenses","许可证","ライセンス"}[i];
                Check(help.DropDownItems[help.DropDownItems.Count-1].Text==caption,"Menú de licencias");
                using(var dialog=new LicenseDialog()){
                    dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new Point(-6000,-6000);
                    dialog.Show();
                    Check(dialog.Text.StartsWith(caption) && dialog.Document.ReadOnly,"Visor de licencias");
                    var files=new[]{"LICENSE-MIT","LICENSE-APACHE","THIRD-PARTY-NOTICES.txt"};
                    for(int tab=0;tab<files.Length;tab++){
                        dialog.Tabs.SelectedIndex=tab;
                        string local=File.ReadAllText(Path.Combine(qa,@"..\..",files[tab]));
                        Check(dialog.Document.Text.Replace("\r","")==local.Replace("\r",""),files[tab]);
                        if(i==0 && tab==0)Capture(dialog,"licencias");
                    }
                    dialog.Close();
                }
            }
            Console.WriteLine("Licencias OK");
            var temporary=Theme.TransientMenu(s);
            bool clicked=false;var choice=temporary.Items.Add("abc",null,delegate{clicked=true;});
            temporary.Show(globe,0,globe.Height);choice.PerformClick();Application.DoEvents();
            Check(clicked && temporary.IsDisposed,"Menús de capas y paleta");
            Console.WriteLine("Idiomas OK");
            s.ClientSize=new Size(935,600);
            Capture(s,"inicio-compacto");
            Check(!s.AiButton.Visible,"AI oculto en inicio");
            s.ClientSize=new Size(1260,690);
            Check(s.OutputSeg.SelectedIndex==1,"Salida predeterminada para Illustrator");
            Check(s.RecognizeItem.Checked,"Reconocimiento por defecto");
            s.RecognizeItem.Checked=false; // Verificar también las capas originales del motor.
            s.OutputSeg.SelectedIndex=0;
            Run(c,"LoadInputImage",Path.Combine(qa,"marca.png"));
            var first=Wait(c);
            var canvas=Field<VectorCanvas>(c,"_canvas");
            Check(canvas.Vector.Palette.Count==3,"Paleta");
            Check(first.Automatic && first.Preset==0 && first.Precision==3,"Detección de logotipo");
            Capture(s,"automatico");
            Check(!s.Home && s.Welcome.Count==1 && s.Views.SelectedIndex==2,"Abrir y recordar la imagen");
            s.ShowTab(1);
            Check(s.Layers.Visible && s.Layers.Enabled,"Panel de capas");
            s.Layers.Toggle(0);
            Check(first.Hidden.Count==1 && canvas.Vector.Hidden.Count==1,"Visibilidad");
            s.ShowHome(true);
            Check(s.Welcome.Visible && !s.Layers.Visible && !s.Status.Visible,"Volver a Inicio");
            Run(c,"LoadInputImage",Path.Combine(qa,"marca.png"));
            Check(!s.Home && Wait(c)==first && first.Hidden.Count==1,"Regresar al documento desde Inicio");
            s.Layers.Toggle(1);
            s.Layers.Toggle(2);
            Check(!Field<FlatButton>(s,"_save").Enabled && !Field<ToolStripMenuItem>(s,"_aiItem").Enabled && s.Layers.Enabled,"La exportación vacía queda bloqueada");
            s.Layers.ShowAll();
            Check(Field<FlatButton>(s,"_save").Enabled && first.Hidden.Count==0,"Mostrar todas");
            canvas.Tool(3);canvas.Tool(4);canvas.Tool(2);
            Check(canvas.Zoom==1f && s.Views.SelectedIndex==2,"Controles del lienzo");
            canvas.Tool(3);canvas.Tool(4);
            s.ShowTab(0);
            s.BackgroundSeg.SelectedIndex=1;
            var cutout=Wait(c);
            Check(cutout.Automatic && cutout.Summary.Contains("Fondo eliminado"),"Fondo automático");
            Run(c,"Start",first,false);
            Check(Wait(c)==first && s.Automatic && s.BackgroundSeg.SelectedIndex==0,"Fondo al restaurar");
            s.ModeSeg.SelectedIndex=1;
            var manual=Wait(c);
            Check(!manual.Automatic && manual.Preset==first.Preset && manual.Epsilon==first.Epsilon
                && File.ReadAllText(manual.SvgPath)==File.ReadAllText(first.SvgPath),"Cambio a manual");
            s.Views.SelectedIndex=1;Capture(s,"comparacion");s.Views.SelectedIndex=2;
            var controls=Field<SectionStack>(s,"_vectorSettings");
            controls.ScrollBy(1500);
            Check(controls.AutoScrollPosition.Y<0,"Desplazarse por los controles manuales");
            controls.ScrollBy(-1500);
            var store=Field<PreferenceStore>(c,"_memory");
            Check(!File.Exists(store.FileName) && s.LearnButton.Enabled,"El análisis no entrena sin aprobación");
            Run(c,"Remember",manual,false);
            Check(store.Count==1 && File.Exists(store.FileName),"Aprendizaje con un clic");
            s.EpsilonRow.Value=1.27;
            s.SmoothRow.Value=2;
            s.BackgroundSeg.SelectedIndex=1;
            Check(Field<RoundState>(c,"_ready")==null,"Exportación anterior accesible");
            var edit=Wait(c);
            Check(canvas.Vector.Palette.Count==3,"Colores extra al quitar el fondo");
            Run(c,"Record",edit);
            Run(c,"SaveResult",edit,Path.Combine(qa,"ajuste.svg"),false);
            Check(File.ReadAllLines(store.FileName).Length==1 && File.ReadAllText(store.FileName).Trim()==edit.Example,"Guardar sustituye el mismo ejemplo");
            Check(new PreferenceStore(folder).Count==1,"Persistencia");
            s.BackgroundSeg.SelectedIndex=0;
            s.ModeSeg.SelectedIndex=0;
            var personal=Wait(c);
            Check(personal.MemorySource=="exact" && personal.Epsilon==1.27 && personal.Smooth==2 && personal.Background==0,"Ajustes personales");
            Capture(s,"aprendizaje");
            Run(c,"ToggleLearning");
            Check(!new PreferenceStore(folder).Enabled && Wait(c).Epsilon==first.Epsilon,"Pausa del aprendizaje");
            Run(c,"ToggleLearning");
            Check(Wait(c).MemorySource=="exact","Reactivar aprendizaje");
            store.Update(null);
            Run(c,"Start",null,false);
            Check(Wait(c).Epsilon==first.Epsilon && store.Count==0,"Volver a fábrica");
            s.ModeSeg.SelectedIndex=1;
            s.BackgroundSeg.SelectedIndex=1;
            edit=Wait(c);
            Run(c,"Record",edit);
            canvas.Vector.ExportPng(Path.Combine(qa,"sin-fondo.png"));
            using(var png=new Bitmap(Path.Combine(qa,"sin-fondo.png"))) {
                Check(png.GetPixel(5,5).A==0 && png.GetPixel(800,800).A==255,"Alfa de PNG");
            }
            s.ClientSize=new Size(940,575);
            Application.DoEvents();
            var tools=Field<Panel>(canvas,"_tools");
            Check(tools.Top>=0 && tools.Bottom<=canvas.Height && Field<FlatButton[]>(canvas,"_buttons")[7].Bottom<=tools.Height,"Barra compacta completa");
            s.ClientSize=new Size(940,620);
            s.ShowTab(1);
            Capture(s,"compacta");
            Check(!s.AiButton.Visible && Field<ToolStripMenuItem>(s,"_aiItem").Enabled,"Acceso AI en ventana compacta");
            s.PresetSel.SelectedIndex=1;
            s.LevelsRow.Value=2;
            Run(c,"Start",first,false);
            Check(Wait(c)==first && s.BackgroundSeg.SelectedIndex==0 && s.PresetSel.SelectedIndex==0,"Historial");
            Check(s.Automatic,"Historial automático");
            s.ModeSeg.SelectedIndex=1;
            s.PresetSel.SelectedIndex=4;
            s.BinaryRow.Value=151;
            Check(Wait(c).Binary==151 && canvas.Vector.Palette.Count==2,"Binario");
            s.PresetSel.SelectedIndex=3; Wait(c);
            s.PresetSel.SelectedIndex=1; Wait(c);
            s.PresetSel.SelectedIndex=2; Wait(c);
            s.PresetSel.SelectedIndex=0;
            s.ModeSeg.SelectedIndex=0;
            Run(c,"LoadInputImage",Path.Combine(qa,"degradado.png"));
            var poster=Wait(c);
            Check(poster.Automatic && poster.Preset==1 && poster.Layout==1 && poster.Levels==2,"Reanálisis de póster");
            s.ModeSeg.SelectedIndex=1;
            Check(File.ReadAllText(Wait(c).SvgPath)==File.ReadAllText(poster.SvgPath),"Ajustes del póster en manual");
            s.ModeSeg.SelectedIndex=0;
            Run(c,"LoadInputImage",Path.Combine(qa,"degradado.png"));
            Run(c,"LoadInputImage",Path.Combine(qa,"marca.png"));
            Wait(c);
            Check(canvas.Original.Width==390 && canvas.Vector.Width==390,"Resultado obsoleto");
            string logo=Path.Combine(qa,"logo.png");
            if(File.Exists(logo)) {
                Run(c,"LoadInputImage",logo);
                Wait(c);
                s.ClientSize=new Size(1260,690);
                s.ShowTab(0);
                Capture(s,"vista-logo");
                canvas.SetZoom(5);
                Capture(s,"zoom");
            }
            s.ClientSize=new Size(1260,690);
            s.ShowTab(0);
            s.OutputSeg.SelectedIndex=1;
            Run(c,"LoadInputImage",Path.GetFullPath(Path.Combine(qa,@"..\..\pruebas\Geometria.png")));
            var shapes04=Wait(c);
            Check(shapes04.Editable && canvas.Vector.Layers.Count==7 && shapes04.Summary.Contains("4 degradados"),
                  "Geometría editable con fondo y seis figuras");
            var shapeDoc=new System.Xml.XmlDocument{XmlResolver=null};
            shapeDoc.Load(shapes04.SvgPath);
            Check(shapeDoc.GetElementsByTagName("circle").Count==3 && shapeDoc.GetElementsByTagName("polygon").Count==3,
                  "Tres círculos y tres triángulos");
            Check(shapeDoc.GetElementsByTagName("linearGradient").Count==2 && shapeDoc.GetElementsByTagName("radialGradient").Count==2,
                  "Dos degradados lineales y dos radiales");
            Large(s);s.ShowTab(1);Capture(s,"geometria-capas");
            s.ShowTab(0);
            TestAi(c,canvas,"Geometria",7);
            s.ClientSize=new Size(1260,690);
            Run(c,"LoadInputImage",Path.GetFullPath(Path.Combine(qa,@"..\..\pruebas\Diseno.png")));
            var objects=Wait(c);
            Check(objects.Editable && objects.Summary.Contains("6 degradados") && canvas.Vector.Layers.Count==19,"Capas con degradados");
            Capture(s,"illustrator");
            Check(canvas.Vector.VisibleSvg(objects.SvgPath)==File.ReadAllText(objects.SvgPath),"Conservar SVG intacto");
            s.ShowTab(1);
            // Ocultar fondo, círculo y su sombra. El SVG de trabajo debe permanecer intacto.
            s.Layers.Toggle(18);
            s.Layers.Toggle(13);
            s.Layers.Toggle(17);
            string subset=Path.Combine(qa,"visibles.svg");
            string filtered=Path.Combine(qa,"visibles.png");
            Run(c,"SaveResult",objects,subset,false);
            Run(c,"SaveResult",objects,filtered,true);
            string xml=File.ReadAllText(subset);
            Check(!xml.Contains("Circulo-Degradado") && !xml.Contains("Fondo-001") &&
                  xml.Contains("Hexagono-Degradado") && xml.Contains("Cuadrado-Degradado"),"Selección SVG");
            var doc=new System.Xml.XmlDocument{XmlResolver=null};
            doc.LoadXml(xml);
            Check(doc.GetElementsByTagName("radialGradient").Count==2 && doc.GetElementsByTagName("g").Count==16,
                "Degradados usados por capas visibles");
            using(var readback=SvgPreview.Read(subset,()=>false))Check(readback.Count==16,"Reabrir la exportación filtrada");
            using(var pixels=new Bitmap(filtered)){
                Check(pixels.GetPixel(312,490).A==0 && pixels.GetPixel(312,756).A==0 &&
                    pixels.GetPixel(795,490).A==255,"Visibilidad PNG");
            }
            Capture(s,"capas");
            s.ShowTab(0);
            s.BackgroundSeg.SelectedIndex=1;
            Check(Wait(c).Summary.Contains("Fondo eliminado") && canvas.Vector.Layers.Count==18,"Retirar solo el fondo");
            string pngPath=Path.Combine(qa,"objetos.png");
            canvas.Vector.ExportPng(pngPath);
            using(var png=new Bitmap(pngPath)) {
                int alpha=png.GetPixel(312,756).A;
                Check(alpha>48 && alpha<80 && png.GetPixel(312,490).A==255 && png.GetPixel(10,10).A==0,"Opacidad de sombra y figura");
                Check(png.GetPixel(312,490).G>png.GetPixel(464,490).G+50,"Degradado radial");
                Check(png.GetPixel(1278,370).G>png.GetPixel(1278,600).G+60,"Degradado lineal");
                Check(png.GetPixel(936,121).A==0 && png.GetPixel(936,164).A==0,"Huecos del 8");
            }
            s.OutputSeg.SelectedIndex=0;
            Wait(c);
            Run(c,"Start",objects,false);
            Check(Wait(c)==objects && s.OutputSeg.SelectedIndex==1 && s.BackgroundSeg.SelectedIndex==0,"Restaurar salida para Illustrator");
            Check(objects.Hidden.Count==3 && canvas.Vector.Hidden.Count==3,"Visibilidad al restaurar");
            s.Layers.ShowAll();
            Check(canvas.Vector.VisibleSvg(objects.SvgPath)==File.ReadAllText(objects.SvgPath),"Reactivar sin perder figuras");
            TestEditing(c,canvas,objects);
            TestRamps(c,canvas);
            TestTools(c,canvas);
            Check(s.Welcome.Count==3,"Límite de recientes");
            string avatar=Path.Combine(qa,"avatar 2.png");
            if(File.Exists(avatar)){
                Large(s);
                Run(c,"LoadInputImage",avatar);
                Wait(c);
                Capture(s,"editor-mascota");
                s.ShowTab(1);Capture(s,"capas-mascota");
                var svg=canvas.Vector;
                string original=svg.VisibleSvg(Field<RoundState>(c,"_ready").SvgPath);
                int changes=0;
                foreach(var layer in svg.Layers) {
                    var color=layer.First;
                    if(color.B>color.R && color.G<166)color=color.G<132?Color.FromArgb(51,36,52):Theme.Accent;
                    else if(color.G>205 && color.B<184)color=Theme.Gold;
                    else if(color.R>218 && color.G<215 && color.B>135)color=color.G<157?Theme.Red:Color.FromArgb(255,156,113);
                    if(svg.Recolor(layer,new[]{color}))changes++;
                }
                canvas.FinishEdit();
                Capture(s,"paleta-mascota");
                var active=Field<RoundState>(c,"_ready");
                Run(c,"SaveResult",active,Path.Combine(qa,"prueba-avatar.svg"),false);
                using(var again=SvgPreview.Read(Path.Combine(qa,"prueba-avatar.svg"),()=>false)){
                    Check(again.Layers.Count==svg.Layers.Count,"Releer las capas de la ilustración");
                    for(int i=0;i<svg.Layers.Count;i++)Check(again.Layers[i].Hex==svg.Layers[i].Hex,"HEX de capa");
                }
                for(int i=0;i<changes;i++)canvas.Undo(false);
                Check(original==svg.VisibleSvg(active.SvgPath),"Restaurar colores del dibujo");
                s.Views.SelectedIndex=1;Capture(s,"comparar-mascota");
                s.ShowHome(true);Capture(s,"inicio-mascota");s.ShowHome(false);
                s.ClientSize=new Size(1260,690);
                s.Views.SelectedIndex=2;s.ShowTab(0);
                Capture(s,"editor-compacto");
            }
            TestStudio(c,canvas);
            TestRecognition(c,canvas);
            TestTypesetting(c,canvas);
            TestPen(c,canvas);
            TestEngine();
            File.Delete(Field<RoundState>(c,"_ready").SvgPath);
            Run(c,"Start",Field<RoundState>(c,"_ready"),false);
            for(int i=0;i<80;i++){ Application.DoEvents(); Thread.Sleep(10); }
            Check(Field<RoundState>(c,"_ready")==null && canvas.Vector==null,"Restauración de ruta ausente");
            s.Close(); host.Dispose(); Application.DoEvents();
            File.Delete(Path.Combine(folder,"idioma.txt"));
            Directory.Delete(folder);
            Check(!Directory.Exists(temp),"Temporales");
            Console.WriteLine("GUI OK"); return 0;
        } catch(Exception ex) { Console.WriteLine(ex); return 1; }
    }
}
