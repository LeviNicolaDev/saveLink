using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinRT.Interop;
using WinUIWindow = Microsoft.UI.Xaml.Window;

namespace SaveLink.App.Platforms.Windows;

internal sealed class WindowsBackgroundIntegration
{
    private readonly WinUIWindow _janela;
    private readonly AppWindow _appWindow;
    private readonly WindowsTrayIcon _trayIcon;
    private bool _encerramentoSolicitado;

    private WindowsBackgroundIntegration(WinUIWindow janela)
    {
        _janela = janela;
        var identificadorNativo = WindowNative.GetWindowHandle(janela);
        var identificadorJanela = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(identificadorNativo);
        _appWindow = AppWindow.GetFromWindowId(identificadorJanela);
        _trayIcon = new WindowsTrayIcon(identificadorNativo, ExibirJanela, EncerrarAplicativo);
        _appWindow.Closing += AoFecharJanela;
        janela.Closed += AoFecharJanela;
    }

    public static void Attach(WinUIWindow janela)
    {
        _ = new WindowsBackgroundIntegration(janela);
    }

    private void AoFecharJanela(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_encerramentoSolicitado)
        {
            return;
        }

        args.Cancel = true;
        sender.Hide();
    }

    private void AoFecharJanela(object sender, WindowEventArgs args)
    {
        _appWindow.Closing -= AoFecharJanela;
        _trayIcon.Dispose();
    }

    private void ExibirJanela()
    {
        _appWindow.Show();
        _trayIcon.RestoreWindow();
    }

    private void EncerrarAplicativo()
    {
        _encerramentoSolicitado = true;
        _janela.Close();
    }
}

internal sealed class WindowsTrayIcon : IDisposable
{
    private const uint MensagemIconeBandeja = 0x8001;
    private const uint MensagemBotaoEsquerdoLiberado = 0x0202;
    private const uint MensagemCliqueDuploEsquerdo = 0x0203;
    private const uint MensagemBotaoDireitoLiberado = 0x0205;
    private const uint MensagemMenuContexto = 0x007B;
    private const uint AcaoAdicionar = 0x00000000;
    private const uint AcaoRemover = 0x00000002;
    private const uint FlagMensagem = 0x00000001;
    private const uint FlagIcone = 0x00000002;
    private const uint FlagDica = 0x00000004;
    private const uint OpcaoMenuString = 0x00000000;
    private const uint OpcaoMenuRetornarComando = 0x0100;
    private const uint OpcaoMenuBotaoDireito = 0x0002;
    private const uint ComandoAbrir = 1;
    private const uint ComandoEncerrar = 2;
    private const int ExibirJanelaNormal = 9;
    private const uint IdentificadorSubclass = 1;
    private readonly IntPtr _identificadorJanela;
    private readonly Action _exibirJanela;
    private readonly Action _encerrarAplicativo;
    private readonly SubclassProcedure _procedimentoJanela;
    private NotifyIconData _dadosIcone;
    private bool _disposed;

    public WindowsTrayIcon(IntPtr identificadorJanela, Action exibirJanela, Action encerrarAplicativo)
    {
        _identificadorJanela = identificadorJanela;
        _exibirJanela = exibirJanela;
        _encerrarAplicativo = encerrarAplicativo;
        _procedimentoJanela = ProcederMensagemJanela;
        _dadosIcone = new NotifyIconData
        {
            Size = (uint)Marshal.SizeOf<NotifyIconData>(),
            Window = identificadorJanela,
            Id = 1,
            Flags = FlagMensagem | FlagIcone | FlagDica,
            CallbackMessage = MensagemIconeBandeja,
            Icon = ObterIconeJanela(identificadorJanela),
            Tip = "SaveLink",
            Info = string.Empty,
            InfoTitle = string.Empty
        };

        if (!SetWindowSubclass(_identificadorJanela, _procedimentoJanela, new UIntPtr(IdentificadorSubclass), UIntPtr.Zero))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        if (!Shell_NotifyIcon(AcaoAdicionar, ref _dadosIcone))
        {
            RemoveWindowSubclass(_identificadorJanela, _procedimentoJanela, new UIntPtr(IdentificadorSubclass));
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    public void RestoreWindow()
    {
        ShowWindow(_identificadorJanela, ExibirJanelaNormal);
        SetForegroundWindow(_identificadorJanela);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Shell_NotifyIcon(AcaoRemover, ref _dadosIcone);
        RemoveWindowSubclass(_identificadorJanela, _procedimentoJanela, new UIntPtr(IdentificadorSubclass));
    }

    private IntPtr ProcederMensagemJanela(
        IntPtr identificadorJanela,
        uint mensagem,
        UIntPtr parametro,
        IntPtr parametroLongo,
        UIntPtr identificadorSubclass,
        UIntPtr dadosSubclass)
    {
        if (mensagem == MensagemIconeBandeja)
        {
            var eventoIcone = unchecked((uint)parametroLongo.ToInt64());
            if (eventoIcone is MensagemBotaoEsquerdoLiberado or MensagemCliqueDuploEsquerdo)
            {
                _exibirJanela();
                return IntPtr.Zero;
            }

            if (eventoIcone is MensagemBotaoDireitoLiberado or MensagemMenuContexto)
            {
                ExibirMenuContexto();
                return IntPtr.Zero;
            }
        }

        return DefSubclassProc(identificadorJanela, mensagem, parametro, parametroLongo);
    }

    private void ExibirMenuContexto()
    {
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        try
        {
            AdicionarComandoMenu(menu, ComandoAbrir, "Abrir SaveLink");
            AdicionarComandoMenu(menu, ComandoEncerrar, "Sair");
            SetForegroundWindow(_identificadorJanela);
            GetCursorPos(out var posicaoCursor);
            var comando = TrackPopupMenu(
                menu,
                OpcaoMenuRetornarComando | OpcaoMenuBotaoDireito,
                posicaoCursor.X,
                posicaoCursor.Y,
                0,
                _identificadorJanela,
                IntPtr.Zero);
            PostMessage(_identificadorJanela, 0, IntPtr.Zero, IntPtr.Zero);

            if (comando == ComandoAbrir)
            {
                _exibirJanela();
            }
            else if (comando == ComandoEncerrar)
            {
                _encerrarAplicativo();
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    private static void AdicionarComandoMenu(IntPtr menu, uint identificadorComando, string texto)
    {
        if (!AppendMenu(menu, OpcaoMenuString, new UIntPtr(identificadorComando), texto))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    private static IntPtr ObterIconeJanela(IntPtr identificadorJanela)
    {
        var icone = SendMessage(identificadorJanela, 0x007F, IntPtr.Zero, IntPtr.Zero);
        return icone != IntPtr.Zero ? icone : LoadIcon(IntPtr.Zero, new IntPtr(32512));
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint Size;
        public IntPtr Window;
        public uint Id;
        public uint Flags;
        public uint CallbackMessage;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;
        public uint State;
        public uint StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;
        public uint TimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;
        public uint InfoFlags;
        public Guid Item;
        public IntPtr BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr SubclassProcedure(
        IntPtr identificadorJanela,
        uint mensagem,
        UIntPtr parametro,
        IntPtr parametroLongo,
        UIntPtr identificadorSubclass,
        UIntPtr dadosSubclass);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(
        IntPtr identificadorJanela,
        SubclassProcedure procedimento,
        UIntPtr identificadorSubclass,
        UIntPtr dadosSubclass);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(
        IntPtr identificadorJanela,
        SubclassProcedure procedimento,
        UIntPtr identificadorSubclass);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(
        IntPtr identificadorJanela,
        uint mensagem,
        UIntPtr parametro,
        IntPtr parametroLongo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIcon(uint acao, ref NotifyIconData dadosIcone);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AppendMenu(IntPtr menu, uint opcoes, UIntPtr identificador, string texto);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint TrackPopupMenu(
        IntPtr menu,
        uint opcoes,
        int x,
        int y,
        int reservado,
        IntPtr identificadorJanela,
        IntPtr retangulo);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out NativePoint posicao);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr identificadorJanela, int comando);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr identificadorJanela);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr identificadorJanela, uint mensagem, IntPtr parametro, IntPtr parametroLongo);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr identificadorJanela, uint mensagem, IntPtr parametro, IntPtr parametroLongo);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadIcon(IntPtr modulo, IntPtr identificadorIcone);
}
