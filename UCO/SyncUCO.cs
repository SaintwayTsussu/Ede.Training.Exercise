using Ede.Uof.EIP.Organization;
using Ede.Uof.EIP.Organization.Util;
using Ede.Uof.Utility.Configuration;
using Ede.Uof.Utility.Data;
using Ede.Uof.Utility.Log;
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Ede.Training.Exercise.Data;
using Ede.Training.Exercise.PO;

namespace Ede.Training.Exercise.UCO
{
    public class SyncUCO
    {
        SyncPO m_SyncPO = new SyncPO();

        string m_Msg = "";
        DepartmentDataSet m_DepDS = new DepartmentDataSet();
        FunctionDataSet m_FunctionDataSet = new FunctionDataSet();
        TitleDataSet m_TitleDataSet = new TitleDataSet();
        FunctionUCO m_FuncUCO = new FunctionUCO();
        TitleUCO m_TitleUCO = new TitleUCO();
        SyncDataSet m_SyncDS = new SyncDataSet();

        public string GetLog()
        {
            return m_Msg;
        }

        public SyncDataSet GetSyncData()
        {
            return m_SyncPO.GetSyncData();
        }

        public string GetGroupIdByGroupCode(DepartmentDataSet depDS, string deptId)
        {

            var groupCode = depDS.Department.Where(x => x.GROUP_CODE == deptId).FirstOrDefault();
            if (groupCode != null)
                return groupCode.GROUP_ID;
            else
                return "";
        }

        string SetLog(string log)
        {
            return string.Format("{0}\r\n{2}:{1}", m_Msg, log, DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss"));
        }

        internal void RunSyncTask(string source)
        {
            UserUCO userUCO = new UserUCO();
            GroupUCO groupUCO = new GroupUCO(GroupType.Department);
            SyncDataSet.TB_DEMO_SYNC_LOGRow logDr = m_SyncDS.TB_DEMO_SYNC_LOG.NewTB_DEMO_SYNC_LOGRow();

            EmployeeUCO empUCO = new EmployeeUCO();
            Setting setting = new Setting();
            Group.Group groupWS = new Group.Group();
            groupWS.Url = setting["SiteUrl"] + "/WebService/Group.asmx";
            int exceptionCount = 0;

           

            //取得來源資料

            try
            {
                m_SyncDS = this.GetSyncData();

                //取得UOF組織資料
                m_DepDS = groupUCO.QueryDepartment();
                m_FunctionDataSet = m_FuncUCO.Query();
                m_TitleDataSet = m_TitleUCO.Query();
            }
            catch (Exception ex)
            {
                m_Msg = this.SetLog($"取得主檔資料失敗，原因{ex.Message}");
                exceptionCount = -999;

                logDr.CREATE_TIME = DateTime.Now;
                logDr.CREATOR = "SyncTask";
                logDr.EXCEPTION_COUNT = exceptionCount;
                logDr.SYNC_ID = Guid.NewGuid().ToString();
                logDr.SYNC_LOG = m_Msg;
                logDr.SYNC_TYPE = source;
                m_SyncPO.InsertLog(logDr);


                return;
            }
            //同步部門
            m_Msg = this.SetLog("開始同步部門資料");
            foreach (var dr in m_SyncDS.TB_DEMO_SYNC_DEPT)
            {
                //用部門代碼找UOF的部門ID
                var groupId = this.GetGroupIdByGroupCode(m_DepDS, dr.DEPT_ID);
                var parentGroupId = this.GetGroupIdByGroupCode(m_DepDS, dr.PARENT_DEPT_ID);

                if(string.IsNullOrEmpty(dr.DEPT_NAME))
                {

                    m_Msg = this.SetLog($"部門代碼{dr.DEPT_ID}的部門名稱空白，無法新增或更新");
                    exceptionCount++;
                    continue;
                }

                if(string.IsNullOrEmpty(parentGroupId))
                {
                    //找不到上層部門，要報錯並無法新增
                    m_Msg = this.SetLog($"找不到部門{dr.DEPT_NAME}{dr.DEPT_ID}的上層部門代碼{dr.PARENT_DEPT_ID}，無法新增");
                    exceptionCount++;
                    continue;
                }

                try
                {
                    if (!string.IsNullOrEmpty(groupId))
                    {
                        //修改
                        string oldParentGroupId = groupUCO.GetParentID( groupId , GroupType.Department);

                        if(oldParentGroupId != parentGroupId)
                        {
                            //執行部門搬移
                            groupUCO.ChangeParent(groupId, parentGroupId, "同步", "同步", source);
                            m_Msg = this.SetLog($"部門{dr.DEPT_NAME}({dr.DEPT_ID})搬移到成功");

                            //重新取得部門資料
                            m_DepDS = groupUCO.QueryDepartment();
                        }

                        string oldName = groupUCO.QueryDepartmentName(groupId);

                        if (oldName != dr.DEPT_NAME)
                        {
                            groupUCO.ChangeName(groupId, dr.DEPT_NAME, "同步","同步", source);
                            m_Msg = this.SetLog($"部門{dr.DEPT_NAME}({dr.DEPT_ID})更名成功");
                        }

                    }
                    else
                    {
                        //新增
                        groupUCO.Create(Guid.NewGuid().ToString(), dr.DEPT_NAME, parentGroupId, "同步","同步" ,source, dr.DEPT_ID);

                        m_Msg = this.SetLog($"新增部門{dr.DEPT_NAME}({dr.DEPT_ID})成功");
                        //重新取得部門資料
                        m_DepDS = groupUCO.QueryDepartment();
                    }

                    groupUCO.EnableDept(groupId, dr.ACTIVE ,"同步", "同步", "同步");
                }
                catch (Exception ex)
                {
                    m_Msg = this.SetLog($"新增或修改部門{dr.DEPT_NAME}({dr.DEPT_ID})失敗，原因{ex.Message}");
                    exceptionCount++;
                }
            }

            //清除部門快取
            groupWS.ClearAllCache();
            m_Msg =SetLog("部門同步結束");

            //同步職稱
            m_Msg = this.SetLog("開始同步職稱資料");
            foreach (var dr in m_SyncDS.TB_DEMO_SYNC_TITLE)
            {
                if (string.IsNullOrEmpty(dr.TITLE_NAME))
                {
                    m_Msg = this.SetLog($"職稱代碼{dr.TITLE_ID}的職稱名稱空白，無法新增或更新");
                    exceptionCount++;
                    continue;
                }

                var titleRow = m_TitleDataSet.Title.Where(x => x.TITLE_NAME == dr.TITLE_NAME).FirstOrDefault();
                try
                {
                    if (titleRow != null)
                    {
                        //修改
                        if (titleRow.TITLE_NAME != dr.TITLE_NAME || titleRow.RANK != dr.RANK)
                        {
                            m_TitleUCO.ChangeTitle(titleRow.TITLE_ID, dr.RANK, dr.TITLE_NAME);
                            m_Msg = this.SetLog($"職稱{dr.TITLE_NAME}({dr.TITLE_ID})更新成功");
                            //重新取得職稱資料
                            m_TitleDataSet = m_TitleUCO.Query();
                        }
                    }
                    else
                    {
                        //新增
                        m_TitleUCO.CreateTitle(Guid.NewGuid().ToString(), dr.RANK, dr.TITLE_NAME);
                        m_Msg = this.SetLog($"職稱{dr.TITLE_NAME}({dr.TITLE_ID})新增成功");
                        //重新取得職稱資料
                        m_TitleDataSet = m_TitleUCO.Query();
                    }


                }
                catch (Exception ex)
                {
                    m_Msg = this.SetLog($"新增或修改職稱{dr.TITLE_NAME}({dr.TITLE_ID})失敗，原因{ex.Message}");
                    exceptionCount++;
                }
            }
            m_Msg = this.SetLog("職稱同步結束");

            //同步職務
            m_Msg = this.SetLog("開始同步職務資料");
            foreach(var dr in m_SyncDS.TB_DEMO_SYNC_FUNC)
            {

                if (string.IsNullOrEmpty(dr.FUNC_NAME))
                {
                    m_Msg = this.SetLog($"職稱代碼{dr.FUNC_ID}的職務名稱空白，無法新增");
                    exceptionCount++;
                    continue;
                }

                var funcRow = m_FunctionDataSet.Function.Where(x => x.FUNC_NAME == dr.FUNC_NAME).FirstOrDefault();
                try
                {
                    if (funcRow == null)
                    {
                        //新增
                        m_FuncUCO.CreateFunction(Guid.NewGuid().ToString(), dr.FUNC_NAME);
                        m_Msg = this.SetLog($"職務{dr.FUNC_NAME}({dr.FUNC_ID})新增成功");
                        //重新取得職務資料
                        m_FunctionDataSet = m_FuncUCO.Query();
                    }

                }
                catch (Exception ex)
                {
                    m_Msg = this.SetLog($"新增職務{dr.FUNC_NAME}({dr.FUNC_ID})失敗，原因{ex.Message}");
                    exceptionCount++;
                }

            }

            m_Msg = this.SetLog("職務同步結束");

            //同步員工
            m_Msg = this.SetLog("開始同步員工資料");
            foreach(var dr in m_SyncDS.TB_DEMO_SYNC_EMPL)
            {
                string userGuid = userUCO.GetGUID(dr.EMP_ID);

                if (string.IsNullOrEmpty(dr.NAME))
                {
                    m_Msg = this.SetLog($"員工代碼{dr.EMP_ID}的員工姓名空白，無法新增或更新");
                    exceptionCount++;
                    continue;
                }

                if(m_SyncDS.TB_DEMO_SYNC_EMPL_DEP.Where(x => x.EMP_ID == dr.EMP_ID && x.ORDERS==0).Count() == 0)
                {
                    m_Msg = this.SetLog($"找不到員工{dr.NAME}({dr.EMP_ID})的部門資料，無法新增或更新");
                    exceptionCount++;
                    continue;
                }

                try
                {
                    if (string.IsNullOrEmpty(userGuid))
                    {
                        //新增員工
                        CreateUser(dr, m_SyncDS.TB_DEMO_SYNC_EMPL_DEP.Where(p=>p.EMP_ID == dr.EMP_ID));
                    }
                    else
                    {
                        //修改員工
                        ModifyUser(dr, m_SyncDS.TB_DEMO_SYNC_EMPL_DEP.Where(p => p.EMP_ID == dr.EMP_ID),userGuid);
                    }
                }
                catch (Exception ex)
                {
                    m_Msg = this.SetLog($"新增或修改員工{dr.NAME}({dr.EMP_ID})失敗，原因{ex.Message}");
                    exceptionCount++;
                }

            }

            m_Msg = this.SetLog("員工同步結束");

            m_Msg = this.SetLog($"同步結束，共有{exceptionCount}筆異常");


            logDr.CREATE_TIME = DateTime.Now;
            logDr.CREATOR = "SyncTask";
            logDr.EXCEPTION_COUNT = exceptionCount;
            logDr.SYNC_ID = Guid.NewGuid().ToString();
            logDr.SYNC_LOG = m_Msg;
            logDr.SYNC_TYPE = source;
            m_SyncPO.InsertLog(logDr);

            Logger.Write("SyncTask" , m_Msg);

        }

        private int ModifyUser(SyncDataSet.TB_DEMO_SYNC_EMPLRow dr, IEnumerable<SyncDataSet.TB_DEMO_SYNC_EMPL_DEPRow> empDepDrs, string userGuid)
        {

            EmployeeUCO empUCO = new EmployeeUCO();
            EmployeeDataSet empDS = new EmployeeDataSet();
          
           

            empDS = empUCO.GetEmployeeByUserGuid(userGuid);
            var empDr = empDS.Employee.FindByUSER_GUID(userGuid);

            empDS.Department.Rows.Clear();
            empDS.Function.Rows.Clear();

            empDr.ACCOUNT = dr.EMP_ID;
            empDr.USER_GUID = userGuid;
            empDr.NAME = dr.NAME;
            empDr.LANG = "";
            empDr.EXPIRE_DATE = DateTime.MaxValue;
            empDr.EMAIL = dr.EMAIL;
            empDr.IS_SUSPENDED = false;
            empDr.ARRIVE_DATE = dr.ARRIVE_DATE;
            empDr.MOBILE = dr.MOBILE;
            empDr.EXT_NUM = dr.EXT_NO;
            empDr.SEX = "";
            empDr.CREATE_DATE = UserTime.GetSystemNowForDb();
            empDr.IS_LOCKED_OUT = false;
            //歸屬部門處理
            foreach (var empDepDr in empDepDrs)
            {
                var depDr = empDS.Department.NewDepartmentRow();
                string groupId = this.GetGroupIdByGroupCode(m_DepDS, empDepDr.DEPT_ID);
                string titleName = GetTitleNameByHRSource(empDepDr.TITLE_ID);
                string titleId = m_TitleUCO.GetTitleID(titleName);
                if (string.IsNullOrEmpty(groupId))
                {
                    m_Msg = this.SetLog($"找不到員工{dr.NAME}({dr.EMP_ID})的部門代碼{empDepDr.DEPT_ID}，無法新增");
                    return 0;
                }

                if (string.IsNullOrEmpty(titleId))
                {
                    m_Msg = this.SetLog($"找不到員工{dr.NAME}({dr.EMP_ID})的職稱{titleName}，無法新增");
                    return 0;
                }


                depDr.GROUP_ID = groupId;
                depDr.USER_GUID = userGuid;
                depDr.ORDERS = empDepDr.ORDERS;
                depDr.TITLE_ID = titleId;
                empDS.Department.AddDepartmentRow(depDr);

                var funcDr = empDS.Function.NewFunctionRow();
                //歸屬職務處理
                foreach (var funcId in empDepDr.FUNC_ID_LIST.Split(','))
                {

                    if (string.IsNullOrEmpty(funcId))
                    {
                        continue;
                    }

                    string funcName = GetFuncNameByHRSource(funcId);
                    string funcIdByUof = m_FuncUCO.GetFunctionID(funcName);
                    funcDr = empDS.Function.NewFunctionRow();
                    funcDr.FUNC_ID = funcIdByUof;
                    funcDr.USER_GUID = userGuid;
                    funcDr.GROUP_ID = groupId;
                    empDS.Function.AddFunctionRow(funcDr);
                }

                //主管職務
                if (empDepDr.SUPERIOR)
                {
                    funcDr = empDS.Function.NewFunctionRow();
                    funcDr.FUNC_ID = "Superior";
                    funcDr.USER_GUID = userGuid;
                    funcDr.GROUP_ID = groupId;
                    empDS.Function.AddFunctionRow(funcDr);
                }

                //簽核職務
                if (empDepDr.SIGNER)
                {
                    funcDr = empDS.Function.NewFunctionRow();
                    funcDr.FUNC_ID = "Signer";
                    funcDr.USER_GUID = userGuid;
                    funcDr.GROUP_ID = groupId;
                    empDS.Function.AddFunctionRow(funcDr);
                }

            }


            DatabaseHelper dbHelper = new DatabaseHelper();
            try
            {
                dbHelper.BeginTransaction();
                //先刪除原有的部門及職務資料
                empUCO.DeleteDeptFunc(userGuid, dbHelper);
                empUCO.Update(empDS, dbHelper);
                dbHelper.CommitTransaction();

                m_Msg = this.SetLog($"修改員工{dr.NAME}({dr.EMP_ID})成功");
            }
            catch (Exception ex)
            {
                dbHelper.RollbackTransaction();
                m_Msg = this.SetLog($"修改員工{dr.NAME}({dr.EMP_ID})失敗，原因{ex.Message}");
                return 0;
            }

            return 1;

        }

        private int CreateUser(SyncDataSet.TB_DEMO_SYNC_EMPLRow dr, IEnumerable<SyncDataSet.TB_DEMO_SYNC_EMPL_DEPRow> empDepDrs)
        {
            EmployeeUCO empUCO = new EmployeeUCO();
            EmployeeDataSet empDS = new EmployeeDataSet();



            var empDr = empDS.Employee.NewEmployeeRow();
            string userGuid = Guid.NewGuid().ToString();
            empDr.ACCOUNT = dr.EMP_ID;
            empDr.USER_GUID = userGuid;
            empDr.NAME = dr.NAME;
            empDr.LANG = "";
            empDr.EXPIRE_DATE = DateTime.MaxValue;
            empDr.EMAIL = dr.EMAIL;
            empDr.IS_SUSPENDED = false;
            empDr.ARRIVE_DATE = dr.ARRIVE_DATE;
            empDr.MOBILE = dr.MOBILE;
            empDr.EXT_NUM = dr.EXT_NO;
            empDr.SEX = "";
            empDr.CREATE_DATE = UserTime.GetSystemNowForDb();
            empDr.IS_LOCKED_OUT = false;

            empDS.Employee.AddEmployeeRow(empDr);


            //歸屬部門處理
            foreach (var empDepDr in empDepDrs)
            {
                var depDr = empDS.Department.NewDepartmentRow();
                string groupId = this.GetGroupIdByGroupCode(m_DepDS, empDepDr.DEPT_ID);
                string titleName = GetTitleNameByHRSource(empDepDr.TITLE_ID);
                string titleId = m_TitleUCO.GetTitleID(titleName);
                if (string.IsNullOrEmpty(groupId))
                {
                    m_Msg = this.SetLog($"找不到員工{dr.NAME}({dr.EMP_ID})的部門代碼{empDepDr.DEPT_ID}，無法新增");
                    return 0;
                }

                if (string.IsNullOrEmpty(titleId))
                {
                    m_Msg = this.SetLog($"找不到員工{dr.NAME}({dr.EMP_ID})的職稱{titleName}，無法新增");
                    return 0;
                }


                depDr.GROUP_ID = groupId;
                depDr.USER_GUID = userGuid;
                depDr.ORDERS = empDepDr.ORDERS;
                depDr.TITLE_ID = titleId;
                empDS.Department.AddDepartmentRow(depDr);

                var funcDr = empDS.Function.NewFunctionRow();
                //歸屬職務處理
                foreach (var funcId in empDepDr.FUNC_ID_LIST.Split(','))
                {
                    if(string.IsNullOrEmpty(funcId))
                    {
                        continue;
                    }
                    string funcName = GetFuncNameByHRSource(funcId);
                    string funcIdByUof = m_FuncUCO.GetFunctionID(funcName);
                    funcDr = empDS.Function.NewFunctionRow();
                    funcDr.FUNC_ID = funcIdByUof;
                    funcDr.USER_GUID = userGuid;
                    funcDr.GROUP_ID = groupId;
                    empDS.Function.AddFunctionRow(funcDr);
                }

                //主管職務
                if (empDepDr.SUPERIOR)
                {
                    funcDr = empDS.Function.NewFunctionRow();
                    funcDr.FUNC_ID = "Superior";
                    funcDr.USER_GUID = userGuid;
                    funcDr.GROUP_ID = groupId;
                    empDS.Function.AddFunctionRow(funcDr);
                }

                //簽核職務
                if (empDepDr.SIGNER)
                {
                    funcDr = empDS.Function.NewFunctionRow();
                    funcDr.FUNC_ID = "Signer";
                    funcDr.USER_GUID = userGuid;
                    funcDr.GROUP_ID = groupId;
                    empDS.Function.AddFunctionRow(funcDr);
                }

            }


            try
            {
                empUCO.Create(empDS);
                m_Msg = this.SetLog($"新增員工{dr.NAME}({dr.EMP_ID})成功");
            }
            catch (Exception ex)
            {
                m_Msg = this.SetLog($"新增員工{dr.NAME}({dr.EMP_ID})失敗，原因{ex.Message}");
                return 0;
            }
            return 1;
        }

        /// <summary>
        /// 取得HR系統的職務名稱對應
        /// </summary>
        /// <param name="funcId"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        private string GetFuncNameByHRSource(string funcId)
        {
            return m_SyncDS.TB_DEMO_SYNC_FUNC.Where(x => x.FUNC_ID == funcId).FirstOrDefault()?.FUNC_NAME;
        }


        /// <summary>
        /// 取得HR系統的職稱名稱對應
        /// </summary>
        /// <param name="tITLE_ID"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        private string GetTitleNameByHRSource(string titleId)
        {
           return m_SyncDS.TB_DEMO_SYNC_TITLE.Where(x => x.TITLE_ID == titleId).FirstOrDefault()?.TITLE_NAME;
        }
    }
}
