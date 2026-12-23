using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Text;
using System.Diagnostics;

namespace FreeClicks {
    internal static class Bridge {
        static readonly SecurityIdentifier User = WindowsIdentity.GetCurrent().User;
        static readonly string Name = "FreeClicks-v1-" + Environment.GetEnvironmentVariable("FREECLICKS_TEST_PREFIX") + User + "-" + Process.GetCurrentProcess().SessionId;

#if CLI
        static int Main(string[] args) {
            Console.OutputEncoding = new UTF8Encoding(false);
            if (args.Length == 0 || args[0] == "--help") {
                Console.WriteLine("fc-agent list\nfc-agent controls ID\nfc-agent move ID AGENT X Y\nfc-agent click ID AGENT X Y [left|right]\nUse client pixels and a single-word agent name. Start FreeClicks.exe first.");
                return 0;
            }
            try {
                using (var pipe = new NamedPipeClientStream(".", Name, PipeDirection.InOut, PipeOptions.None, TokenImpersonationLevel.Identification)) {
                    pipe.Connect(1500);
                    var writer = new BinaryWriter(pipe);
                    string command = String.Join(" ", args);
                    if (Encoding.UTF8.GetByteCount(command)>127) { Console.Error.WriteLine("Command too long"); return 1; }
                    writer.Write(command);
                    writer.Flush();
                    string result = new BinaryReader(pipe).ReadString();
                    Console.WriteLine(result);
                    return result.StartsWith("ERROR ") ? 1 : 0;
                }
            } catch (Exception e) {
                Console.Error.WriteLine("Cannot reach FreeClicks.exe. " + e.Message);
                return 2;
            }
        }
#else
        internal static void Serve(Func<string,string> handle) {
            var acl = new PipeSecurity();
            acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
            acl.AddAccessRule(new PipeAccessRule(User,PipeAccessRights.FullControl,AccessControlType.Allow));
            while (true) {
                using (var pipe = new NamedPipeServerStream(Name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096,4096,acl)) {
                    pipe.WaitForConnection();
                    try {
                        using (var timeout = new Timer(delegate { pipe.Dispose(); },null,5000,Timeout.Infinite)) {
                            var reader = new BinaryReader(pipe);
                            int length = reader.ReadByte();
                            if (length >= 128) continue;
                            var data = reader.ReadBytes(length);
                            if (data.Length != length) continue;
                            string result = handle(Encoding.UTF8.GetString(data));
                            var writer = new BinaryWriter(pipe);
                            writer.Write(result);
                            writer.Flush();
                            pipe.WaitForPipeDrain();
                        }
                    } catch (IOException) {} catch (InvalidOperationException) {}
                }
            }
        }
#endif
    }
}



