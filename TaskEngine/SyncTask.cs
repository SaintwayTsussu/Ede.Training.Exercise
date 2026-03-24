using Ede.Uof.EIP.Organization;
using Ede.Uof.EIP.Organization.Util;
using Ede.Uof.Utility.Task;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Ede.Training.Exercise.Data;
using Ede.Training.Exercise.UCO;

namespace Training.TaskEngine
{
    public class SyncTask : BaseTask
    {
        public override void Run(params string[] args)
        {

            SyncUCO syncUCO = new SyncUCO();
            if(args.Length ==0)
            {

                syncUCO.RunSyncTask("排程");
            }
            else
            {

                syncUCO.RunSyncTask("手動");
            }


        }
    }
}
