using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace VectorKai.Ui
{
    internal sealed class Asistente : Form
    {
        readonly Paquete paquete;
        readonly Bitmap portada;
        static readonly Color Naranja=Color.FromArgb(255,124,28),Gris=Color.FromArgb(182,184,191),
            Borde=Color.FromArgb(53,54,59),Negro=Color.FromArgb(16,17,19);
        readonly Button seguir=new Button(),volver=new Button(),salir=new Button();
        readonly CheckBox inicio=new CheckBox(),escritorio=new CheckBox(),abrir=new CheckBox();
        readonly Label ruta=new Label();
        int pagina,avance;
        string estado="";
        public Asistente(Paquete p)
        {
            paquete=p;
            Text="Instalar "+Paquete.Nombre;
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            ClientSize=new Size(808,496);FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
            DoubleBuffered=true;BackColor=Negro;ForeColor=Color.White;
            Font=new Font("Segoe UI",10);
            using(var s=typeof(Asistente).Assembly.GetManifestResourceStream("VectorKai.Cover"))
            using(var img=Image.FromStream(s)) portada=new Bitmap(img);
            Boton(seguir,627,145,true);Boton(volver,511,102,false);Boton(salir,340,114,false);
            seguir.Click+=delegate{
                if(pagina==0)Pagina(1);
                else if(pagina==1)Instalar();
                else if(pagina==3){
                    if(abrir.Checked)try{
                        Process.Start(new ProcessStartInfo(paquete.Programa){WorkingDirectory=paquete.Carpeta});
                    }catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}
                    Close();
                }
            };
            volver.Text="Atrás";volver.Click+=delegate{Pagina(0);};
            salir.Text="Cancelar";salir.Click+=delegate{Close();};
            AcceptButton=seguir;CancelButton=salir;
            Opcion(inicio,"Añadir al menú Inicio",274,true);
            Opcion(escritorio,"Crear un acceso en el escritorio",310,true);
            Opcion(abrir,"Abrir VectorKai Studio al terminar",330,true);
            ruta.Text=paquete.Carpeta; ruta.ForeColor=Color.White; ruta.BackColor=Color.FromArgb(32,33,37);
            ruta.SetBounds(346,188,426,63);ruta.Padding=new Padding(10,0,8,0);
            ruta.TextAlign=ContentAlignment.MiddleLeft;ruta.AutoEllipsis=true;Controls.Add(ruta);
            FormClosing+=delegate(object sender,FormClosingEventArgs e){if(pagina==2)e.Cancel=true;};
            Pagina(0);
        }
        void Boton(Button b,int x,int w,bool principal){
            b.SetBounds(x,424,w,44);b.Cursor=Cursors.Hand;
            b.Font=new Font("Segoe UI",10,FontStyle.Bold);
            b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
            b.BackColor=principal?Naranja:Negro;
            b.FlatAppearance.MouseOverBackColor=principal?Color.FromArgb(255,153,74):Borde;
            b.ForeColor=principal?Negro:Gris;
            Controls.Add(b);
        }
        void Opcion(CheckBox c,string t,int y,bool activo){
            c.Text=t;c.Checked=activo;c.SetBounds(349,y,410,32);
            c.Cursor=Cursors.Hand;Controls.Add(c);
        }
        void Pagina(int n){
            pagina=n;
            volver.Visible=inicio.Visible=escritorio.Visible=ruta.Visible=n==1;
            abrir.Visible=n==3;salir.Visible=n<2;seguir.Visible=n!=2;
            seguir.Text=n==0?"Continuar":n==1?"Instalar":"Finalizar";
            Invalidate();
        }
        void Instalar(){
            bool menu=inicio.Checked,desk=escritorio.Checked;
            avance=0;estado="Comprobando la carpeta";Pagina(2);
            var worker=new Thread(new ThreadStart(delegate{
                try{
                    paquete.Instalar(menu,desk,delegate(int pct,string archivo){
                        BeginInvoke(new Action(delegate{avance=pct;estado=archivo;Invalidate();}));
                    });
                    BeginInvoke(new Action(delegate{Pagina(3);}));
                }catch(Exception ex){
                    BeginInvoke(new Action(delegate{
                        Pagina(1);MessageBox.Show(this,ex.Message,"No se pudo instalar",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    }));
                }
            }));
            worker.SetApartmentState(ApartmentState.STA);worker.Start();
        }
        static void Etiqueta(Graphics g,string texto,int x,int y,int w,int h,int size,Color color,bool bold=false){
            using(var f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,texto,f,new Rectangle(x,y,w,h),color,
                    TextFormatFlags.WordBreak|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(Negro);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(portada,new Rectangle(0,0,304,496),new Rectangle(189,0,496,809),GraphicsUnit.Pixel);
            using(var fade=new LinearGradientBrush(new Point(0,287),new Point(0,496),Color.Transparent,Color.FromArgb(254,6,6,8)))
                {fade.WrapMode=WrapMode.TileFlipXY;g.FillRectangle(fade,0,287,304,209);}
            StudioMark.Draw(g,new Rectangle(24,404,176,64));
            using(var line=new Pen(Borde))g.DrawLine(line,304,398,808,398);
            Mascot.Draw(g,346,31,40);
            Etiqueta(g,"VectorKai Studio",395,35,218,42,22,Color.White,true);
            Etiqueta(g,"BETA  0.4.2",684,41,100,22,14,Naranja,true);
            for(int i=0;i<3;i++)using(var b=new SolidBrush(i<=Math.Min(pagina,2)?Naranja:Borde))
                g.FillRectangle(b,348+i*143,89,136,3);
            string[] titulos={"Instala VectorKai","Opciones de instalación","Instalando VectorKai","Todo listo"};
            Etiqueta(g,titulos[pagina],346,106,442,45,30,Color.White,true);
            if(pagina==0){
                Etiqueta(g,"Convierte tus imágenes en vectores editables desde tu equipo.",348,163,419,68,18,Gris);
                string[] filas={"Motor local con trazado automático","Capas, nodos y degradados editables","Ejemplos para empezar a diseñar"};
                for(int i=0;i<3;i++){
                    int y=241+i*36;
                    using(var pen=new Pen(Naranja,2.4f))g.DrawLines(pen,new[]{new Point(350,y+10),new Point(355,y+15),new Point(365,y+4)});
                    Etiqueta(g,filas[i],379,y-2,380,32,16,Color.White);
                }
                Etiqueta(g,"Solo para tu cuenta de Windows",348,356,422,28,14,Gris);
            }else if(pagina==1){
                Etiqueta(g,"Carpeta de destino",348,158,405,29,16,Gris);
                Etiqueta(g,"Se conservarán las versiones anteriores.",348,356,427,30,14,Gris);
            }else if(pagina==2){
                Etiqueta(g,estado,348,185,420,60,16,Gris);
                using(var b=new SolidBrush(Borde))g.FillRectangle(b,348,247,420,7);
                using(var b=new SolidBrush(Naranja))g.FillRectangle(b,348,247,420*avance/100,7);
                Etiqueta(g,avance+" %",348,272,350,40,22,Naranja,true);
            }else{
                Etiqueta(g,"VectorKai Studio ya está instalado.",348,163,423,56,18,Gris);
                Etiqueta(g,"Prueba Geometría.png",348,222,423,40,19,Naranja,true);
                Etiqueta(g,"Abre el tercer ejemplo de Inicio y selecciona una capa para cambiar su degradado.",348,260,412,68,16,Color.White);
            }
        }
        internal void Capturas(){
            StartPosition=FormStartPosition.Manual;Location=new Point(-20000,-20000);
            ShowInTaskbar=false;Show();
            for(int i=0;i<4;i++){
                avance=65;estado="Geometria.png";Pagina(i);Refresh();
                using(var b=new Bitmap(Width,Height)){
                    DrawToBitmap(b,new Rectangle(0,0,Width,Height));b.Save("asistente-"+i+".png",System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            Close();
        }
        protected override void Dispose(bool disposing){if(disposing&&portada!=null)portada.Dispose();base.Dispose(disposing);}
    }
}