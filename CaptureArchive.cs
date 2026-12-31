using System;
using System.IO;
using System.Security.Cryptography;

// Only enabled after the destination has been classified as ordinary dictation.
// Keep a short tail in RAM. The per-take entropy never leaves this process.
partial class Speech {
    internal const int BlockBytes=960000;
    volatile bool ordinary;
    FileStream archive;
    byte[] entropy;
    long archived;
    bool memoryOnly;
    void Spill(){
        if(!ordinary || memoryOnly || pcm.Length<BlockBytes)return;
        try{
            if(archive==null){
                entropy=new byte[32];
                using(var rng=RandomNumberGenerator.Create())rng.GetBytes(entropy);
                archive=new FileStream(Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()),
                    FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,4096,FileOptions.DeleteOnClose);
            }
            var block=pcm.ToArray();
            byte[] encrypted;
            try{encrypted=ProtectedData.Protect(block,entropy,DataProtectionScope.CurrentUser);}
            finally{Array.Clear(block,0,block.Length);}
            var size=BitConverter.GetBytes(encrypted.Length);
            archive.Write(size,0,size.Length);
            archive.Write(encrypted,0,encrypted.Length);
            archived+=pcm.Length;
            Array.Clear(pcm.GetBuffer(),0,(int)pcm.Length);
            pcm.SetLength(0);
        }catch(IOException){memoryOnly=true;}
        catch(UnauthorizedAccessException){memoryOnly=true;}
        catch(CryptographicException){memoryOnly=true;}
    }
    // Read only complete committed blocks, even if the last disk write failed.
    System.Collections.Generic.IEnumerable<byte[]> Blocks(){
        if(archived>0){
            archive.Position=0;
            var reader=new BinaryReader(archive);
            long left=archived;
            while(left>0){
                int n=reader.ReadInt32();
                if(n<=0 || n>2*BlockBytes)throw new IOException("Invalid temporary recording.");
                byte[] b=ProtectedData.Unprotect(reader.ReadBytes(n),entropy,DataProtectionScope.CurrentUser);
                try{left-=b.Length;yield return b;}
                finally{Array.Clear(b,0,b.Length);}
            }
        }
        if(pcm.Length!=0)yield return pcm.GetBuffer();
    }
    public void ClearCapture(){
        if(entropy!=null)Array.Clear(entropy,0,entropy.Length);
        try{if(archive!=null)archive.Dispose();}catch(IOException){}
        Array.Clear(pcm.GetBuffer(),0,(int)pcm.Length);
        pcm.Dispose();
    }
    internal static bool CheckArchive(){
        var s=new Speech{ordinary=true,keepQueue=false};
        try{
            for(int i=0;i<3001;i++)s.Accept(new byte[640]);
            if(s.archived!=2*BlockBytes || s.pcm.Length!=640)return false;
            int blocks=0;
            foreach(var b in s.Blocks())blocks++;
            return blocks==3;
        }finally{s.ClearCapture();}
    }
}
