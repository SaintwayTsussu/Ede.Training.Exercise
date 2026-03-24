using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Ede.Training.Exercise.Data;

namespace Ede.Training.Exercise.PO
{
    internal class SyncPO : Ede.Uof.Utility.Data.BasePersistentObject
    {
        internal SyncDataSet GetSyncData()
        {
            SyncDataSet ds = new SyncDataSet();

            string cmdTxt = @" SELECT 
						 [DEPT_ID] , 
						 [DEPT_NAME] , 
						 [PARENT_DEPT_ID] , 
						 [ACTIVE]  
					 FROM [dbo].[TB_DEMO_SYNC_DEPT] ";

            ds.Load(this.m_db.ExecuteReader(cmdTxt), LoadOption.OverwriteChanges, ds.TB_DEMO_SYNC_DEPT);

            cmdTxt = @" SELECT 
						 [EMP_ID] , 
						 [NAME] , 
						 [EMAIL] , 
						 [ARRIVE_DATE] , 
						 [LEAVE_DATE] , 
						 [EXT_NO] , 
						 [MOBILE] , 
						 [ACTIVE]  
					 FROM [dbo].[TB_DEMO_SYNC_EMPL] ";
          
			ds.Load(this.m_db.ExecuteReader(cmdTxt), LoadOption.OverwriteChanges, ds.TB_DEMO_SYNC_EMPL);

            cmdTxt = @" SELECT 
					 [EMP_ID] , 
					 [DEPT_ID] , 
					 [TITLE_ID] , 
					 [FUNC_ID_LIST] , 
					 [ORDERS] , 
					 [SUPERIOR] , 
					 [SIGNER]  
				 FROM [dbo].[TB_DEMO_SYNC_EMPL_DEP] ";
            ds.Load(this.m_db.ExecuteReader(cmdTxt), LoadOption.OverwriteChanges, ds.TB_DEMO_SYNC_EMPL_DEP);

            cmdTxt = @" SELECT 
					 [FUNC_ID] , 
					 [FUNC_NAME]  
				 FROM [dbo].[TB_DEMO_SYNC_FUNC] ";

            ds.Load(this.m_db.ExecuteReader(cmdTxt), LoadOption.OverwriteChanges, ds.TB_DEMO_SYNC_FUNC);

            cmdTxt = @" SELECT 
					 [TITLE_ID] , 
					 [TITLE_NAME] , 
					 [RANK]  
				 FROM [dbo].[TB_DEMO_SYNC_TITLE] ";

            ds.Load(this.m_db.ExecuteReader(cmdTxt), LoadOption.OverwriteChanges, ds.TB_DEMO_SYNC_TITLE);
            return ds;

        }

        internal void InsertLog(SyncDataSet.TB_DEMO_SYNC_LOGRow dr)
        {
            string cmdTxt = @"  INSERT INTO [dbo].[TB_DEMO_SYNC_LOG]  
(	 [SYNC_ID] , 
	 [SYNC_TYPE] , 
	 [SYNC_LOG] , 
	 [EXCEPTION_COUNT] , 
	 [CREATOR] , 
	 [CREATE_TIME]  
) 
 VALUES 
 (	 @SYNC_ID , 
	 @SYNC_TYPE , 
	 @SYNC_LOG , 
	 @EXCEPTION_COUNT , 
	 @CREATOR , 
	 @CREATE_TIME  
)";

            this.m_db.AddParameter("@SYNC_ID", dr.SYNC_ID);
            this.m_db.AddParameter("@SYNC_TYPE", dr.SYNC_TYPE);
            this.m_db.AddParameter("@SYNC_LOG", dr.SYNC_LOG);
            this.m_db.AddParameter("@EXCEPTION_COUNT", dr.EXCEPTION_COUNT);
            this.m_db.AddParameter("@CREATOR", dr.CREATOR);
            this.m_db.AddParameter("@CREATE_TIME", dr.CREATE_TIME);

            this.m_db.ExecuteNonQuery(cmdTxt);

        }
    }
}
